import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ArrowLeft, RotateCcw } from 'lucide-react';
import { Button, FormError, Muted, OwlMark, PageHeader, useToast } from '../../components/common';
import { useInstance } from '../../contexts/InstanceContext';
import { useAssistantChat } from '../../hooks/useAssistantChat';
import { useCreateFromAssistant } from '../../hooks/useCreateFromAssistant';
import type { PathFacts, PathNeed } from '../../services/assistant/assistantService';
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

export function AssistantPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const { status } = useInstance();
  const chat = useAssistantChat();
  const create = useCreateFromAssistant();
  const [focusToken, setFocusToken] = useState(0);
  const [nameConflict, setNameConflict] = useState(false);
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

  // Quando o último caminho pedido é validado, a conversa continua sozinha com o resumo do que foi informado.
  async function handleValidate(need: PathNeed, path: string) {
    const result = await chat.validatePath(need.key, path, need.expects);
    if (!result.facts) return result;

    const needs = lastReply?.needs ?? [];
    const allDone = needs.every((n) => n.key === need.key || paths[n.key]);
    if (allDone) {
      const informed: Record<string, PathFacts> = { [need.key]: result.facts };
      const lines = needs
        .map((n) => {
          const facts = n.key === need.key ? result.facts! : paths[n.key];
          return `${n.key}: ${facts.path} (${describeFacts(facts)})`;
        })
        .join('\n');
      void chat.send(`Caminhos informados:\n${lines}`, informed);
    }
    return result;
  }

  async function handleCreate(newName?: string) {
    if (!proposal) return;
    const automation = await create.execute({
      fileContent: proposal.fileContent,
      analysisHash: proposal.analysis.analysisHash,
      paths: Object.values(paths).map((p) => ({ key: p.key, path: p.path })),
      opensPullRequests: proposal.opensPullRequests,
      newName,
    });
    if (automation) {
      toast.show('Rascunho criado. Revise e ative quando quiser.', 'success');
      navigate(`/automations/${automation.id}`);
    } else if (create.getErrors()[0]?.startsWith('Já existe uma automação')) {
      setNameConflict(true);
    }
  }

  function handleReset() {
    chat.reset();
    create.reset();
    setNameConflict(false);
  }

  return (
    <Page>
      <PageHeader
        title="Criar com Claude"
        subtitle="Descreva o que você precisa e o Claude monta a automação"
        actions={
          <>
            <Link to="/automations">
              <Button>
                <ArrowLeft size={14} /> Automações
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
            <h3>O que você quer automatizar?</h3>
            <Muted>
              Conte o que precisa, com a frequência e onde guardar o resultado. Se faltar algo, como
              o caminho de uma pasta ou de um repositório, o Claude pergunta.
            </Muted>
            <Examples>
              {EXAMPLES.map((example) => (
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
            onSuggestion={(text) => void chat.send(text)}
          />
        )}

        <Panels>
          {!chat.sending &&
            pendingNeeds.map((need) => (
              <PathRequestCard
                key={need.key}
                need={need}
                facts={paths[need.key]}
                disabled={chat.sending}
                onValidate={handleValidate}
              />
            ))}
          {!chat.sending && proposal && (
            <ProposalReview
              proposal={proposal}
              paths={paths}
              creating={create.loading}
              error={create.error}
              nameConflict={nameConflict}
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
        <Composer
          sending={chat.sending}
          disabled={!claudeReady || chat.limitReached}
          placeholder={
            proposal
              ? 'Descreva o que ajustar na proposta'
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
