import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ArrowLeft, RotateCcw } from 'lucide-react';
import { Button, FormError, Muted, OwlMark, PageHeader, useToast } from '../../components/common';
import { useInstance } from '../../contexts/InstanceContext';
import { useAutomation } from '../../hooks/useAutomation';
import { useAssistantChat } from '../../hooks/useAssistantChat';
import { useCreateFromAssistant } from '../../hooks/useCreateFromAssistant';
import { useWorkspaces } from '../../hooks/useWorkspaces';
import type { PathFacts, PathNeed } from '../../services/assistant/assistantService';
import type { WorkspaceResponse } from '../../services/workspace/workspaceService';
import { workspaceKey } from '../../utils/workspaceKey';
import { AttachedWorkspaces } from './components/AttachedWorkspaces/AttachedWorkspaces';
import { Composer } from './components/Composer/Composer';
import { MessageList } from './components/MessageList/MessageList';
import { PathRequestCard, describeFacts } from './components/PathRequestCard/PathRequestCard';
import { ProposalReview } from './components/ProposalReview/ProposalReview';
import {
  Example,
  Examples,
  Footer,
  Intro,
  Notice,
  Page,
  Panels,
  Thread,
} from './AssistantPage.styles';

const EXAMPLES = [
  'Toda segunda às 9h, listar os PRs abertos há mais de 3 dias no meu repositório e me avisar com um resumo',
  'Todo dia às 18h, organizar os arquivos da pasta Downloads por tipo e me dizer o que foi movido',
  'Toda sexta às 17h, resumir os commits da semana do meu repositório em um changelog salvo na pasta Documentos',
];

const EDIT_EXAMPLES = [
  'Mude o horário para todo dia às 8h',
  'Deixe as instruções mais objetivas e peça o resultado em tópicos',
  'Adicione uma etapa que me envie o resumo por e-mail',
];

export function AssistantPage() {
  // Com :id na rota, a conversa edita essa automação; sem, cria uma nova (RN-I10).
  const { id: automationId } = useParams();
  const editing = Boolean(automationId);
  const { automation: target, error: targetError } = useAutomation(automationId);
  const backTo = editing ? `/automations/${automationId}` : '/automations';
  const examples = editing ? EDIT_EXAMPLES : EXAMPLES;
  const navigate = useNavigate();
  const toast = useToast();
  const { status } = useInstance();
  const chat = useAssistantChat(automationId);
  const create = useCreateFromAssistant();
  const { workspaces } = useWorkspaces();
  // Pastas que a pessoa anexou pelo seletor (as informadas a pedido do Claude ficam nos cartões de caminho).
  const [attachedKeys, setAttachedKeys] = useState<string[]>([]);
  const [attachError, setAttachError] = useState<string | null>(null);
  const [focusToken, setFocusToken] = useState(0);
  const [nameConflict, setNameConflict] = useState(false);
  const [choice, setChoice] = useState<string | null>(null);
  const choiceRef = useRef<string | null>(null);
  const thread = useRef<HTMLDivElement>(null);

  const claudeReady = status?.claudeCode.ready ?? true;
  const { messages, lastReply, paths } = chat;
  const pendingNeeds = lastReply?.needs ?? [];
  const proposal = lastReply?.proposal ?? null;

  useEffect(() => {
    // Só o chat rola (não a página): acompanha a última mensagem, o cartão de caminho e a revisão.
    const area = thread.current;
    if (area) area.scrollTo({ top: area.scrollHeight, behavior: 'smooth' });
  }, [messages.length, chat.sending, nameConflict, proposal]);

  // A cada resposta nova do Claude, a escolha da resposta anterior não vale mais.
  useEffect(() => {
    choiceRef.current = null;
    setChoice(null);
  }, [lastReply]);

  // Uma resposta pode pedir mais de uma coisa ao mesmo tempo (caminhos e uma das opções sugeridas). A conversa só segue quando
  // tudo o que estava pendente foi preenchido, e segue uma vez só, com o resumo de tudo.
  const needsChoice = pendingNeeds.length > 0 && (lastReply?.suggestions.length ?? 0) > 0;

  function continueIfComplete(known: Record<string, PathFacts>, picked: string | null) {
    if (!pendingNeeds.every((need) => known[need.key])) return;
    if (needsChoice && picked === null) return;

    const lines = pendingNeeds
      .map((need) => `${need.key}: ${known[need.key].path} (${describeFacts(known[need.key])})`)
      .join('\n');
    const informed = Object.fromEntries(pendingNeeds.map((need) => [need.key, known[need.key]]));
    void chat.send(`Caminhos informados:\n${lines}${picked ? `\n\n${picked}` : ''}`, informed);
  }

  async function handleValidate(need: PathNeed, path: string) {
    const result = await chat.validatePath(need.key, path, need.expects);
    if (result.facts) continueIfComplete({ ...paths, [need.key]: result.facts }, choiceRef.current);
    return result;
  }

  // Sem nada mais pendente, a sugestão é a resposta e já envia; com caminhos a preencher, ela só fica marcada.
  function handleSuggestion(text: string) {
    if (pendingNeeds.length === 0) {
      void chat.send(text);
      return;
    }

    const next = choiceRef.current === text ? null : text;
    choiceRef.current = next;
    setChoice(next);
    continueIfComplete(paths, next);
  }

  async function handleAttach(workspace: WorkspaceResponse) {
    setAttachError(null);
    const key = workspaceKey(workspace.name, Object.keys(paths));
    const result = await chat.validatePath(key, workspace.path);
    if (result.error) setAttachError(result.error);
    else setAttachedKeys((current) => [...current, key]);
  }

  function handleDetach(key: string) {
    chat.removePath(key);
    setAttachedKeys((current) => current.filter((attached) => attached !== key));
  }

  const attached = attachedKeys.map((key) => paths[key]).filter(Boolean);

  const missing = [
    ...pendingNeeds.filter((need) => !paths[need.key]).map((need) => need.label),
    ...(needsChoice && choice === null ? ['escolher uma das opções'] : []),
  ];

  async function handleCreate(newName?: string) {
    if (!proposal) return;
    const automation = await create.execute({
      fileContent: proposal.fileContent,
      analysisHash: proposal.analysis.analysisHash,
      paths: Object.values(paths).map((p) => ({ key: p.key, path: p.path })),
      opensPullRequests: proposal.opensPullRequests,
      newName,
      automationId,
    });
    if (automation) {
      toast.show(
        editing
          ? 'Alterações aplicadas. Revise e ative de novo quando quiser.'
          : 'Rascunho criado. Revise e ative quando quiser.',
        'success',
      );
      navigate(`/automations/${automation.id}`);
    } else if (create.getErrors()[0]?.startsWith('Já existe uma automação')) {
      setNameConflict(true);
    }
  }

  function handleReset() {
    chat.reset();
    create.reset();
    setNameConflict(false);
    setAttachedKeys([]);
    setAttachError(null);
  }

  return (
    <Page>
      <PageHeader
        title={editing ? 'Editar com Claude' : 'Criar com Claude'}
        subtitle={
          editing
            ? `Diga o que mudar em ${target?.definition.name ?? 'a automação'} e o Claude ajusta`
            : 'Descreva o que você precisa e o Claude monta a automação'
        }
        actions={
          <>
            <Link to={backTo}>
              <Button>
                <ArrowLeft size={14} /> {editing ? 'Automação' : 'Automações'}
              </Button>
            </Link>
            {messages.length > 0 && (
              <Button onClick={handleReset}>
                <RotateCcw size={14} /> Nova conversa
              </Button>
            )}
          </>
        }
      />

      <Thread ref={thread}>
        {editing && targetError && <FormError message={targetError} />}
        {!claudeReady && (
          <Notice>
            O Claude Code não está pronto.{' '}
            {status?.claudeCode.message ?? 'Verifique a instalação e o acesso.'}{' '}
            <Link to="/settings">Abrir configurações</Link>
          </Notice>
        )}

        {messages.length === 0 ? (
          <Intro>
            <OwlMark size={48} />
            <h3>{editing ? 'O que você quer mudar?' : 'O que você quer automatizar?'}</h3>
            <Muted>
              {editing
                ? 'Peça qualquer mudança: instruções, etapas, permissões, gatilhos, destino ou e-mail. O Claude conhece a automação como ela está hoje e pergunta se faltar algo.'
                : 'Conte o que precisa, com a frequência e onde guardar o resultado. Se faltar algo, como o caminho de uma pasta ou de um repositório, o Claude pergunta.'}
            </Muted>
            <Examples>
              {examples.map((example) => (
                <Example
                  key={example}
                  type="button"
                  disabled={!claudeReady || chat.sending}
                  onClick={() => chat.send(example)}
                >
                  {example}
                </Example>
              ))}
            </Examples>
          </Intro>
        ) : (
          <MessageList
            messages={messages}
            sending={chat.sending}
            disabled={chat.sending || chat.limitReached}
            onSuggestion={handleSuggestion}
            selectedSuggestion={choice}
          />
        )}

        <Panels>
          {!chat.sending &&
            pendingNeeds.map((need) => (
              <PathRequestCard
                key={need.key}
                need={need}
                workspaces={workspaces}
                facts={paths[need.key]}
                disabled={chat.sending}
                onValidate={handleValidate}
              />
            ))}
          {!chat.sending && needsChoice && missing.length > 0 && (
            <Muted role="status">
              A conversa continua quando tudo estiver preenchido. Falta: {missing.join('; ')}.
            </Muted>
          )}
          {!chat.sending && proposal && (
            <ProposalReview
              proposal={proposal}
              paths={paths}
              creating={create.loading}
              error={create.error}
              nameConflict={nameConflict}
              editing={editing}
              onCreate={handleCreate}
              onAdjust={() => setFocusToken((token) => token + 1)}
            />
          )}
        </Panels>

        <FormError message={chat.error} />
        {chat.limitReached && (
          <Notice>
            A conversa chegou ao limite. Comece uma nova conversa com o que já foi decidido.{' '}
            <Button size="sm" onClick={handleReset}>
              Nova conversa
            </Button>
          </Notice>
        )}
      </Thread>

      <Footer>
        <AttachedWorkspaces
          workspaces={workspaces}
          attached={attached}
          disabled={!claudeReady || chat.sending || chat.limitReached}
          error={attachError}
          onAttach={handleAttach}
          onRemove={handleDetach}
        />
        <Composer
          sending={chat.sending}
          disabled={!claudeReady || chat.limitReached}
          placeholder={
            proposal
              ? 'Descreva o que ajustar na proposta'
              : editing
                ? 'Descreva o que mudar na automação'
                : 'Descreva a automação que você precisa'
          }
          focusToken={focusToken}
          onSend={(text) => chat.send(text)}
          onCancel={chat.cancel}
        />
        <Muted>
          Cada resposta usa o Claude Code da sua conta, então consome um pouco do seu uso.
        </Muted>
      </Footer>
    </Page>
  );
}
