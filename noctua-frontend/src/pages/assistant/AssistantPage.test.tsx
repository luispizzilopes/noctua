import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../components/common';
import {
  assistantService,
  type AssistantReply,
  type PathFacts,
} from '../../services/assistant/assistantService';
import { conversation, exchange, message } from '../../test/assistantFixtures';
import { AssistantPage } from './AssistantPage';

vi.mock('../../services/assistant/assistantService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../services/assistant/assistantService')>()),
  assistantService: {
    list: vi.fn(),
    get: vi.fn(),
    create: vi.fn(),
    rename: vi.fn(),
    remove: vi.fn(),
    sendMessage: vi.fn(),
    validatePath: vi.fn(),
    removePath: vi.fn(),
    discard: vi.fn(),
    apply: vi.fn(),
  },
}));

vi.mock('../../hooks/useAutomations', () => ({
  useAutomations: () => ({
    automations: [{ id: 'a1', name: 'Preço do MacBook' }],
    total: 1,
    loading: false,
    error: null,
    reload: vi.fn(),
  }),
}));

vi.mock('../../hooks/useAutomation', () => ({
  useAutomation: (id?: string) => ({
    automation: id ? { id, definition: { name: 'Preço do MacBook' } } : null,
    loading: false,
    error: null,
  }),
}));

vi.mock('../../hooks/useWorkspaces', () => ({
  useWorkspaces: () => ({ workspaces: [], loading: false, error: null, reload: vi.fn() }),
}));

const instance = vi.hoisted(() => ({ ready: true, operatingSystem: 'macos' as string | null }));
vi.mock('../../contexts/InstanceContext', () => ({
  useInstance: () => ({
    status: { claudeCode: { ready: instance.ready, message: instance.ready ? null : 'Sem login' } },
  }),
  useOperatingSystem: () => instance.operatingSystem,
}));

const service = vi.mocked(assistantService);

const facts: PathFacts = {
  key: 'repo',
  path: '/x/repo',
  kind: 'Repository',
  name: 'repo',
  defaultBranch: 'main',
  projectFiles: ['package.json'],
};

const askPath: AssistantReply = {
  kind: 'question',
  message: 'Qual é o repositório?',
  suggestions: [],
  needs: [{ key: 'repo', label: 'Repositório do app', expects: 'Repository' }],
  proposal: null,
};

const proposal: AssistantReply = {
  kind: 'proposal',
  message: 'Montei a automação.',
  suggestions: [],
  needs: [],
  proposal: {
    fileContent: '{"formatVersion":1}',
    opensPullRequests: false,
    analysis: {
      formatVersion: 1,
      noctuaVersion: '1.0.0',
      author: null,
      exportedAt: null,
      analysisHash: 'hash1',
      modelProfiles: [],
      boards: [],
      warnings: [],
      automations: [
        {
          name: 'Corrigir bugs',
          description: 'Procura bugs',
          tags: [],
          variables: [],
          modelProfile: null,
          destination: null,
          steps: [],
          triggers: [{ type: 'Interval', description: 'a cada 60 min' }],
          pendencies: [{ kind: 'Workspace', key: 'repo', expects: 'Repository', steps: ['s'] }],
          allowedCommands: ['npm test'],
          allowedSites: [],
          mcpServers: [],
          unrestrictedSteps: [],
          conflict: null,
          warnings: [],
        },
      ],
    },
  },
};

function renderPage(entry = '/assistant') {
  render(
    <ToastProvider>
      <MemoryRouter initialEntries={[entry]}>
        <Routes>
          <Route path="/assistant/:conversationId?" element={<AssistantPage />} />
          <Route path="/automations/:id" element={<div>editor da automação</div>} />
          <Route path="/settings" element={<div>configurações</div>} />
        </Routes>
      </MemoryRouter>
    </ToastProvider>,
  );
}

// A resposta do servidor a uma mensagem: grava a troca e devolve as duas mensagens.
const reply = (answer: AssistantReply) => exchange('mensagem', answer);

async function type(text: string) {
  await userEvent.type(screen.getByLabelText('Mensagem para o Claude'), text);
  await userEvent.keyboard('{Enter}');
}

describe('AssistantPage', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    service.list.mockResolvedValue([]);
    service.create.mockResolvedValue(conversation());
    service.remove.mockResolvedValue(undefined);
    instance.ready = true;
    instance.operatingSystem = 'macos';
  });

  it('mostra exemplos e avisa do consumo', () => {
    renderPage();
    expect(screen.getByText('O que você quer automatizar?')).toBeTruthy();
    expect(screen.getByText(/consome um pouco do seu uso/)).toBeTruthy();
    expect(
      screen.getAllByRole('button').some((b) => /pasta Downloads/.test(b.textContent ?? '')),
    ).toBe(true);
  });

  it.each([
    ['windows', 'C:\\Users\\voce\\projetos\\app'],
    ['macos', '/Users/voce/projetos/app'],
    ['linux', '/home/voce/projetos/app'],
    [null, 'Caminho completo da pasta'],
  ])('mostra o exemplo de caminho do sistema da instância (%s)', async (os, example) => {
    instance.operatingSystem = os;
    service.sendMessage.mockResolvedValueOnce(reply(askPath));
    renderPage();

    await type('corrigir bugs no meu repositório');

    const field = await screen.findByLabelText(/Caminho do repositório git/);
    expect(field.getAttribute('placeholder')).toBe(example);
  });

  it('pede o caminho, valida e continua a conversa sozinho', async () => {
    service.sendMessage
      .mockResolvedValueOnce(reply(askPath))
      .mockResolvedValueOnce(reply(proposal));
    service.validatePath.mockResolvedValue(facts);
    renderPage();

    await type('corrigir bugs no meu repositório');
    expect(await screen.findByText('Repositório do app')).toBeTruthy();

    await userEvent.type(screen.getByLabelText(/Caminho do repositório git/), '/x/repo');
    await userEvent.click(screen.getByRole('button', { name: 'Validar e usar' }));

    expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
    const second = service.sendMessage.mock.calls[1];
    expect(second[0]).toBe('c1');
    expect(second[1]).toContain('/x/repo');
    expect(second[2]).toEqual([{ key: 'repo', path: '/x/repo' }]);
    expect(screen.getByText('Corrigir bugs')).toBeTruthy();
  });

  it('mostra o motivo quando o caminho é recusado e deixa tentar de novo', async () => {
    service.sendMessage.mockResolvedValueOnce(reply(askPath));
    service.validatePath.mockRejectedValue(new Error('x'));
    renderPage();

    await type('oi');
    await userEvent.type(await screen.findByLabelText(/Caminho do repositório git/), '/home');
    await userEvent.click(screen.getByRole('button', { name: 'Validar e usar' }));

    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.getByLabelText(/Caminho do repositório git/)).toBeTruthy();
  });

  it('cria o rascunho e abre o editor', async () => {
    service.sendMessage.mockResolvedValueOnce(reply(proposal));
    service.apply.mockResolvedValue({ id: 'a1', definition: { name: 'Corrigir bugs' } } as never);
    renderPage();

    await type('corrigir bugs');
    await userEvent.click(await screen.findByRole('button', { name: 'Criar rascunho' }));

    expect(await screen.findByText('editor da automação')).toBeTruthy();
    // O conteúdo da proposta não viaja de volta: o servidor aplica o que gravou (RN-I17).
    expect(service.apply).toHaveBeenCalledWith('c1', expect.any(String), undefined);
  });

  it('oferece outro nome quando o nome já existe', async () => {
    service.sendMessage.mockResolvedValueOnce(reply(proposal));
    service.apply
      .mockRejectedValueOnce(
        Object.assign(new Error('x'), {
          isAxiosError: true,
          response: {
            status: 409,
            data: {
              detail: 'Já existe uma automação com esse nome. Sugestão: "Corrigir bugs (2)".',
            },
          },
        }),
      )
      .mockResolvedValueOnce({ id: 'a2', definition: { name: 'Corrigir bugs (2)' } } as never);
    renderPage();

    await type('corrigir bugs');
    await userEvent.click(await screen.findByRole('button', { name: 'Criar rascunho' }));

    const input = await screen.findByLabelText(/Já existe uma automação com esse nome/);
    expect((input as HTMLInputElement).value).toBe('Corrigir bugs (2)');
    await userEvent.click(screen.getByRole('button', { name: 'Criar rascunho' }));

    await waitFor(() =>
      expect(service.apply).toHaveBeenLastCalledWith('c1', expect.any(String), 'Corrigir bugs (2)'),
    );
  });

  it('descarta a proposta pendente sem criar nada', async () => {
    service.sendMessage.mockResolvedValueOnce(reply(proposal));
    service.discard.mockResolvedValue({ ...message('Assistant', 'x'), proposalState: 'Discarded' });
    renderPage();

    await type('corrigir bugs');
    await userEvent.click(await screen.findByRole('button', { name: 'Descartar' }));

    expect(await screen.findByText('Proposta descartada.')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Criar rascunho' })).toBeNull();
    expect(service.apply).not.toHaveBeenCalled();
  });

  describe('conversas gravadas', () => {
    const saved = (overrides: Parameters<typeof conversation>[0] = {}) =>
      conversation({
        id: 'c9',
        title: 'Relatório semanal',
        messages: [message('User', 'crie um relatório')],
        ...overrides,
      });

    it('reabre a conversa pelo endereço, com a proposta pendente pronta para revisar', async () => {
      service.get.mockResolvedValue(
        saved({
          messages: [
            message('User', 'crie um relatório'),
            message('Assistant', 'Montei a automação.', proposal, 'Pending'),
          ],
        }),
      );
      renderPage('/assistant/c9');

      expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
      expect(screen.getByText('crie um relatório')).toBeTruthy();
      expect(service.get).toHaveBeenCalledWith('c9');
    });

    it('proposta aplicada aparece só como histórico, com o link da automação e sem ação de aplicar', async () => {
      const applied = {
        ...message('Assistant', 'Montei a automação.', proposal, 'Applied'),
        appliedAtUtc: '2026-12-22T10:00:00Z',
        appliedAutomationId: 'a5',
      };
      service.get.mockResolvedValue(saved({ messages: [message('User', 'crie'), applied] }));
      renderPage('/assistant/c9');

      expect(await screen.findByText(/Aplicada/)).toBeTruthy();
      expect(screen.getByRole('link', { name: 'Abrir automação' }).getAttribute('href')).toBe(
        '/automations/a5',
      );
      expect(screen.queryByRole('button', { name: 'Criar rascunho' })).toBeNull();
      expect(screen.queryByRole('button', { name: 'Aplicar alterações' })).toBeNull();
    });

    it('proposta substituída fica no histórico sem ações', async () => {
      service.get.mockResolvedValue(
        saved({
          messages: [
            message('User', 'crie'),
            message('Assistant', 'Primeira versão.', proposal, 'Superseded'),
          ],
        }),
      );
      renderPage('/assistant/c9');

      expect(await screen.findByText('Substituída por uma proposta mais recente.')).toBeTruthy();
      expect(screen.queryByText('Revise antes de criar')).toBeNull();
    });

    it('mostra o alvo e a aplicação de uma conversa de edição', async () => {
      service.get.mockResolvedValue(
        saved({
          targetAutomationId: 'a1',
          targetAutomationName: 'Preço do MacBook',
          messages: [
            message('User', 'mude o horário'),
            message('Assistant', 'Ajustei.', proposal, 'Pending'),
          ],
        }),
      );
      renderPage('/assistant/c9');

      expect(await screen.findByText('Revise antes de aplicar')).toBeTruthy();
      expect(screen.getByText(/Editando: Preço do MacBook/)).toBeTruthy();
      expect(screen.getByRole('button', { name: 'Aplicar alterações' })).toBeTruthy();
    });

    it('alvo excluído avisa, mantém o histórico e não oferece aplicar nem enviar', async () => {
      service.get.mockResolvedValue(
        saved({
          targetAutomationId: 'a1',
          targetMissing: true,
          messages: [
            message('User', 'mude o horário'),
            message('Assistant', 'Ajustei.', proposal, 'Pending'),
          ],
        }),
      );
      renderPage('/assistant/c9');

      expect(await screen.findByText(/não existe mais/)).toBeTruthy();
      expect(screen.getByText('mude o horário')).toBeTruthy();
      expect(screen.queryByRole('button', { name: 'Aplicar alterações' })).toBeNull();
      expect(
        (screen.getByLabelText('Mensagem para o Claude') as HTMLTextAreaElement).disabled,
      ).toBe(true);
    });

    it('com ?automation= começa uma conversa de edição daquela automação', async () => {
      service.sendMessage.mockResolvedValueOnce(reply(askPath));
      renderPage('/assistant?automation=a1');

      expect(await screen.findByText('O que você quer mudar?')).toBeTruthy();
      await type('mude o horário');

      await waitFor(() => expect(service.create).toHaveBeenCalledWith('a1'));
    });

    it('não pede para escolher o alvo: o Claude deduz que é uma edição e a tela passa a mostrar a automação', async () => {
      service.sendMessage.mockResolvedValueOnce(
        exchange('mude o horário do Preço do MacBook', proposal, [], {
          id: 'a1',
          name: 'Preço do MacBook',
        }),
      );
      renderPage();

      expect(screen.queryByLabelText('O que o Claude vai fazer')).toBeNull();
      expect(screen.getByText('O que você quer automatizar?')).toBeTruthy();

      await type('mude o horário do Preço do MacBook');

      expect(await screen.findByText('Revise antes de aplicar')).toBeTruthy();
      expect(screen.getByText(/Editando: Preço do MacBook/)).toBeTruthy();
      expect(screen.getByRole('button', { name: 'Aplicar alterações' })).toBeTruthy();
      expect(service.create).toHaveBeenCalledWith(null);
    });

    it('"Nova conversa" limpa o chat de uma conversa aberta e não volta para ela', async () => {
      service.get.mockResolvedValue(saved());
      renderPage('/assistant/c9');
      expect(await screen.findByText('crie um relatório')).toBeTruthy();

      await userEvent.click(screen.getByRole('button', { name: 'Nova conversa' }));

      expect(await screen.findByText('O que você quer automatizar?')).toBeTruthy();
      expect(screen.queryByText('crie um relatório')).toBeNull();
      // Não é redirecionado de volta para a conversa que acabou de sair da tela.
      await new Promise((resolve) => setTimeout(resolve, 50));
      expect(screen.queryByText('crie um relatório')).toBeNull();
      expect(service.get).toHaveBeenCalledTimes(1);
    });

    it('depois de "Nova conversa", a primeira mensagem cria outra conversa e a abre', async () => {
      service.get.mockResolvedValue(saved());
      service.create.mockResolvedValue(conversation({ id: 'c10' }));
      service.sendMessage.mockResolvedValueOnce(reply(askPath));
      renderPage('/assistant/c9');
      await screen.findByText('crie um relatório');

      await userEvent.click(screen.getByRole('button', { name: 'Nova conversa' }));
      await type('outra coisa');

      expect(await screen.findByText('Qual é o repositório?')).toBeTruthy();
      expect(service.sendMessage.mock.calls[0][0]).toBe('c10');
      expect(screen.queryByText('crie um relatório')).toBeNull();
    });

    it('lista as conversas gravadas e abre uma delas', async () => {
      service.list.mockResolvedValue([
        {
          id: 'c9',
          title: 'Relatório semanal',
          targetAutomationId: 'a1',
          targetAutomationName: 'Preço do MacBook',
          targetMissing: false,
          createdAtUtc: '2026-12-22T10:00:00Z',
          updatedAtUtc: '2026-12-22T10:00:00Z',
        },
      ]);
      service.get.mockResolvedValue(saved());
      renderPage();

      await userEvent.click(screen.getByRole('button', { name: 'Histórico' }));
      await userEvent.click(await screen.findByText('Relatório semanal'));

      expect(await screen.findByText('crie um relatório')).toBeTruthy();
      expect(service.get).toHaveBeenCalledWith('c9');
    });

    it('exclui uma conversa depois de confirmar', async () => {
      const item = {
        id: 'c9',
        title: 'Relatório semanal',
        targetAutomationId: null,
        targetAutomationName: null,
        targetMissing: false,
        createdAtUtc: '2026-12-22T10:00:00Z',
        updatedAtUtc: '2026-12-22T10:00:00Z',
      };
      service.list.mockResolvedValueOnce([item]).mockResolvedValue([]);
      renderPage();
      // As ações do item só aceitam o ponteiro com o mouse em cima (CSS :hover, que o jsdom não avalia).
      const user = userEvent.setup({ pointerEventsCheck: 0 });

      await user.click(screen.getByRole('button', { name: 'Histórico' }));
      await user.click(await screen.findByRole('button', { name: 'Excluir Relatório semanal' }));
      await user.click(screen.getByRole('button', { name: 'Excluir' }));

      await waitFor(() => expect(service.remove).toHaveBeenCalledWith('c9'));
    });
  });

  it('com o Claude indisponível, avisa e desabilita o envio', () => {
    instance.ready = false;
    renderPage();
    expect(screen.getByText(/O Claude Code não está pronto/)).toBeTruthy();
    expect((screen.getByLabelText('Mensagem para o Claude') as HTMLTextAreaElement).disabled).toBe(
      true,
    );
  });

  it('esvazia o campo na hora de enviar, sem esperar a resposta do Claude', async () => {
    let answer!: (value: ReturnType<typeof reply>) => void;
    service.sendMessage.mockReturnValue(new Promise((resolve) => (answer = resolve)));
    renderPage();

    await type('corrigir bugs');

    expect((screen.getByLabelText('Mensagem para o Claude') as HTMLTextAreaElement).value).toBe('');
    expect(screen.getByRole('status')).toBeTruthy(); // "Claude está pensando"
    answer(reply(askPath));
    expect(await screen.findByText('Repositório do app')).toBeTruthy();
  });

  it('devolve o texto ao campo quando o envio falha', async () => {
    service.sendMessage.mockRejectedValue(new Error('x'));
    renderPage();

    await type('corrigir bugs');

    await waitFor(() =>
      expect((screen.getByLabelText('Mensagem para o Claude') as HTMLTextAreaElement).value).toBe(
        'corrigir bugs',
      ),
    );
  });

  describe('com caminho e opção pendentes ao mesmo tempo', () => {
    const askBoth: AssistantReply = {
      ...askPath,
      message: 'Onde salvo e com qual nome?',
      suggestions: ['relatorio.md', 'resumo.md'],
    };

    async function startAskingBoth() {
      service.sendMessage
        .mockResolvedValueOnce(reply(askBoth))
        .mockResolvedValueOnce(reply(proposal));
      service.validatePath.mockResolvedValue(facts);
      renderPage();
      await type('salvar um relatório');
      await screen.findByText('Repositório do app');
    }

    async function validateRepo() {
      await userEvent.type(screen.getByLabelText(/Caminho do repositório git/), '/x/repo');
      await userEvent.click(screen.getByRole('button', { name: 'Validar e usar' }));
    }

    it('validar o caminho sozinho não continua a conversa', async () => {
      await startAskingBoth();

      await validateRepo();

      expect(await screen.findByText(/Falta: escolher uma das opções/)).toBeTruthy();
      expect(service.sendMessage).toHaveBeenCalledTimes(1);
    });

    it('escolher a opção sozinha não continua e mostra o que falta', async () => {
      await startAskingBoth();

      await userEvent.click(screen.getByRole('button', { name: 'resumo.md' }));

      expect(screen.getByRole('button', { name: 'resumo.md' }).getAttribute('aria-pressed')).toBe(
        'true',
      );
      expect(screen.getByText(/Falta: Repositório do app/)).toBeTruthy();
      expect(service.sendMessage).toHaveBeenCalledTimes(1);
    });

    it('com o caminho e a opção preenchidos, continua uma vez só com os dois', async () => {
      await startAskingBoth();

      await validateRepo();
      await userEvent.click(screen.getByRole('button', { name: 'resumo.md' }));

      expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
      expect(service.sendMessage).toHaveBeenCalledTimes(2);
      const content = service.sendMessage.mock.calls[1][1];
      expect(content).toContain('/x/repo');
      expect(content).toContain('resumo.md');
    });

    it('a ordem inversa (opção e depois caminho) também continua uma vez só', async () => {
      await startAskingBoth();

      await userEvent.click(screen.getByRole('button', { name: 'relatorio.md' }));
      await validateRepo();

      expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
      expect(service.sendMessage).toHaveBeenCalledTimes(2);
      expect(service.sendMessage.mock.calls[1][1]).toContain('relatorio.md');
    });

    it('clicar de novo na opção desmarca e volta a esperar', async () => {
      await startAskingBoth();

      await userEvent.click(screen.getByRole('button', { name: 'relatorio.md' }));
      await userEvent.click(screen.getByRole('button', { name: 'relatorio.md' }));
      await validateRepo();

      expect(await screen.findByText(/Falta: escolher uma das opções/)).toBeTruthy();
      expect(service.sendMessage).toHaveBeenCalledTimes(1);
    });
  });

  it('só com sugestões (sem caminho pendente), clicar na opção continua na hora', async () => {
    service.sendMessage
      .mockResolvedValueOnce(
        reply({ ...askPath, needs: [], suggestions: ['toda segunda', 'todo dia'] }),
      )
      .mockResolvedValueOnce(reply(proposal));
    renderPage();

    await type('quero um relatório');
    await userEvent.click(await screen.findByRole('button', { name: 'todo dia' }));

    expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
    expect(service.sendMessage.mock.calls[1][1]).toBe('todo dia');
  });
});
