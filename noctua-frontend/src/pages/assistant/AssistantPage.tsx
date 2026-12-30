import { useEffect, useRef, useState } from 'react';
import { MessageSquarePlus } from 'lucide-react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { Button, FormError, Muted, OwlMark, PageHeader, useToast } from '../../components/common';
import { useInstance } from '../../contexts/InstanceContext';
import { useAutomation } from '../../hooks/useAutomation';
import { useAssistantChat } from '../../hooks/useAssistantChat';
import { useAssistantConversations } from '../../hooks/useAssistantConversations';
import { useWorkspaces } from '../../hooks/useWorkspaces';
import type { PathFacts, PathNeed } from '../../services/assistant/assistantService';
import type { WorkspaceResponse } from '../../services/workspace/workspaceService';
import { workspaceKey } from '../../utils/workspaceKey';
import { AttachedWorkspaces } from './components/AttachedWorkspaces/AttachedWorkspaces';
import { Composer } from './components/Composer/Composer';
import { HistoryMenu } from './components/HistoryMenu/HistoryMenu';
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
  // Com :conversationId na rota abre a conversa gravada; sem, é uma conversa nova. Não há seletor: o Claude deduz pela conversa se é
  // criação ou edição de qual automação (RN-I15). Só o atalho do editor ('Editar com Claude') já chega com ?automation=<id>.
  const { conversationId: routeId } = useParams();
  const [searchParams] = useSearchParams();
  const selectedTarget = searchParams.get('automation');
  const navigate = useNavigate();
  const toast = useToast();
  const { status } = useInstance();
  const chat = useAssistantChat(routeId, selectedTarget);
  const conversations = useAssistantConversations();
  const { workspaces } = useWorkspaces();
  const targetId = chat.conversation ? chat.conversation.targetAutomationId : selectedTarget;
  const editing = Boolean(targetId);
  const { automation: target, error: targetError } = useAutomation(targetId ?? undefined);
  const targetMissing = chat.conversation?.targetMissing ?? false;
  const examples = editing ? EDIT_EXAMPLES : EXAMPLES;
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
  // A única proposta que ainda pode ser aplicada; as outras ficam só no histórico (RN-I16, RN-I17).
  const pending = chat.pendingProposal;
  const proposal = pending?.reply?.proposal ?? null;

  useEffect(() => {
    // Só o chat rola (não a página): acompanha a última mensagem, o cartão de caminho e a revisão.
    const area = thread.current;
    if (area) area.scrollTo({ top: area.scrollHeight, behavior: 'smooth' });
  }, [messages.length, chat.sending, nameConflict, proposal]);

  // A conversa nova ganha endereço depois da primeira troca gravada; a lista de conversas acompanha o que foi gravado.
  const { conversationId, messages: stored, announced, ackAnnounced } = chat;
  const { refresh: refreshConversations } = conversations;
  useEffect(() => {
    if (announced && !routeId) {
      navigate(`/assistant/${announced}`, { replace: true });
      ackAnnounced();
    }
  }, [announced, routeId, navigate, ackAnnounced]);
  useEffect(() => {
    if (conversationId && stored.length > 0) void refreshConversations();
  }, [conversationId, stored.length, refreshConversations]);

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
    if (!pending) return;
    const automation = await chat.applyProposal.execute(pending.id, newName);
    if (automation) {
      toast.show(
        editing
          ? 'Alterações aplicadas. Revise e ative de novo quando quiser.'
          : 'Rascunho criado. Revise e ative quando quiser.',
        'success',
      );
      navigate(`/automations/${automation.id}`);
    } else if (chat.applyProposal.getErrors()[0]?.startsWith('Já existe uma automação')) {
      setNameConflict(true);
    }
  }

  function handleNew() {
    chat.applyProposal.reset();
    setNameConflict(false);
    setAttachedKeys([]);
    setAttachError(null);
    navigate('/assistant');
  }

  async function handleRename(id: string, title: string) {
    const renamed = await conversations.rename.execute(id, title);
    if (!renamed) return false;
    if (id === chat.conversationId) chat.setTitle(renamed.title);
    await conversations.refresh();
    return true;
  }

  async function handleDelete(id: string) {
    const removed = await conversations.remove.execute(id);
    if (removed === null) return false;
    await conversations.refresh();
    if (id === chat.conversationId) handleNew();
    return true;
  }

  const targetName = chat.conversation?.targetAutomationName ?? target?.definition.name;

  return (
    <Page $chatting={messages.length > 0}>
      <PageHeader
        title="Assistente"
        subtitle={
          editing
            ? `Editando: ${targetName ?? 'automação'}. Diga o que mudar e o Claude ajusta`
            : 'Descreva o que você precisa e o Claude monta a automação'
        }
        actions={
          <>
            {targetId && !targetMissing && (
              <Link to={`/automations/${targetId}`}>Abrir automação</Link>
            )}
            <HistoryMenu
              conversations={conversations.conversations}
              activeId={chat.conversationId}
              loading={conversations.loading}
              error={conversations.error}
              disabled={chat.sending}
              onOpen={(id) => navigate(`/assistant/${id}`)}
              onRename={async (id, title) => (await handleRename(id, title)) ?? false}
              onDelete={async (id) => (await handleDelete(id)) ?? false}
              renameError={conversations.rename.error}
              deleteError={conversations.remove.error}
            />
            <Button onClick={handleNew} disabled={chat.sending}>
              <MessageSquarePlus size={14} /> Nova conversa
            </Button>
          </>
        }
      />

      <Thread ref={thread}>
        {editing && targetError && !targetMissing && <FormError message={targetError} />}
        <FormError message={chat.loadError} />
        {targetMissing && (
          <Notice>
            A automação dessa conversa não existe mais. O histórico continua aqui, mas não dá para
            aplicar novas propostas: comece uma nova conversa.
          </Notice>
        )}
        {!claudeReady && (
          <Notice>
            O Claude Code não está pronto.{' '}
            {status?.claudeCode.message ?? 'Verifique a instalação e o acesso.'}{' '}
            <Link to="/settings">Abrir configurações</Link>
          </Notice>
        )}

        {chat.loading ? (
          <Muted role="status">Abrindo a conversa…</Muted>
        ) : messages.length === 0 ? (
          <Intro>
            <OwlMark size={48} />
            <h3>{editing ? 'O que você quer mudar?' : 'O que você quer automatizar?'}</h3>
            <Muted>
              {editing
                ? 'Peça qualquer mudança: instruções, etapas, permissões, gatilhos, destino ou e-mail. O Claude conhece a automação como ela está hoje e pergunta se faltar algo.'
                : 'Conte o que precisa, com a frequência e onde guardar o resultado, ou diga qual automação existente quer mudar: o Claude entende se é uma nova ou uma edição. Se faltar algo, como o caminho de uma pasta ou de um repositório, ele pergunta.'}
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
          {!chat.sending && proposal && !targetMissing && (
            <ProposalReview
              proposal={proposal}
              paths={paths}
              creating={chat.applyProposal.loading}
              error={chat.applyProposal.error}
              nameConflict={nameConflict}
              editing={editing}
              onCreate={handleCreate}
              onAdjust={() => setFocusToken((token) => token + 1)}
              onDiscard={() => pending && chat.discardProposal(pending.id)}
            />
          )}
        </Panels>

        <FormError message={chat.error} />
        {chat.limitReached && (
          <Notice>
            A conversa chegou ao limite. Comece uma nova conversa com o que já foi decidido.{' '}
            <Button size="sm" onClick={handleNew}>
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
          disabled={!claudeReady || chat.limitReached || targetMissing}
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
