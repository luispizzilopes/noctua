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
import { AssistantPage } from './AssistantPage';

vi.mock('../../services/assistant/assistantService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../services/assistant/assistantService')>()),
  assistantService: { sendMessage: vi.fn(), validatePath: vi.fn(), create: vi.fn() },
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

function renderPage() {
  render(
    <ToastProvider>
      <MemoryRouter initialEntries={['/automations/assistant']}>
        <Routes>
          <Route path="/automations/assistant" element={<AssistantPage />} />
          <Route path="/automations/:id" element={<div>editor da automação</div>} />
          <Route path="/settings" element={<div>configurações</div>} />
        </Routes>
      </MemoryRouter>
    </ToastProvider>,
  );
}

async function type(text: string) {
  await userEvent.type(screen.getByLabelText('Mensagem para o Claude'), text);
  await userEvent.keyboard('{Enter}');
}

describe('AssistantPage', () => {
  beforeEach(() => {
    vi.resetAllMocks();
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
    service.sendMessage.mockResolvedValueOnce(askPath);
    renderPage();

    await type('corrigir bugs no meu repositório');

    const field = await screen.findByLabelText(/Caminho do repositório git/);
    expect(field.getAttribute('placeholder')).toBe(example);
  });

  it('pede o caminho, valida e continua a conversa sozinho', async () => {
    service.sendMessage.mockResolvedValueOnce(askPath).mockResolvedValueOnce(proposal);
    service.validatePath.mockResolvedValue(facts);
    renderPage();

    await type('corrigir bugs no meu repositório');
    expect(await screen.findByText('Repositório do app')).toBeTruthy();

    await userEvent.type(screen.getByLabelText(/Caminho do repositório git/), '/x/repo');
    await userEvent.click(screen.getByRole('button', { name: 'Validar e usar' }));

    expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
    const second = service.sendMessage.mock.calls[1];
    expect(second[0].at(-1)?.content).toContain('/x/repo');
    expect(second[1]).toEqual([{ key: 'repo', path: '/x/repo' }]);
    expect(screen.getByText('Corrigir bugs')).toBeTruthy();
  });

  it('mostra o motivo quando o caminho é recusado e deixa tentar de novo', async () => {
    service.sendMessage.mockResolvedValueOnce(askPath);
    service.validatePath.mockRejectedValue(new Error('x'));
    renderPage();

    await type('oi');
    await userEvent.type(await screen.findByLabelText(/Caminho do repositório git/), '/home');
    await userEvent.click(screen.getByRole('button', { name: 'Validar e usar' }));

    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.getByLabelText(/Caminho do repositório git/)).toBeTruthy();
  });

  it('cria o rascunho e abre o editor', async () => {
    service.sendMessage.mockResolvedValueOnce(proposal);
    service.create.mockResolvedValue({ id: 'a1' } as never);
    renderPage();

    await type('corrigir bugs');
    await userEvent.click(await screen.findByRole('button', { name: 'Criar rascunho' }));

    expect(await screen.findByText('editor da automação')).toBeTruthy();
    expect(service.create).toHaveBeenCalledWith(
      expect.objectContaining({
        fileContent: '{"formatVersion":1}',
        analysisHash: 'hash1',
        opensPullRequests: false,
      }),
    );
  });

  it('oferece outro nome quando o nome já existe', async () => {
    service.sendMessage.mockResolvedValueOnce(proposal);
    service.create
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
      .mockResolvedValueOnce({ id: 'a2' } as never);
    renderPage();

    await type('corrigir bugs');
    await userEvent.click(await screen.findByRole('button', { name: 'Criar rascunho' }));

    const input = await screen.findByLabelText(/Já existe uma automação com esse nome/);
    expect((input as HTMLInputElement).value).toBe('Corrigir bugs (2)');
    await userEvent.click(screen.getByRole('button', { name: 'Criar rascunho' }));

    await waitFor(() =>
      expect(service.create).toHaveBeenLastCalledWith(
        expect.objectContaining({ newName: 'Corrigir bugs (2)' }),
      ),
    );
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
    let answer!: (reply: AssistantReply) => void;
    service.sendMessage.mockReturnValue(new Promise((resolve) => (answer = resolve)));
    renderPage();

    await type('corrigir bugs');

    expect((screen.getByLabelText('Mensagem para o Claude') as HTMLTextAreaElement).value).toBe('');
    expect(screen.getByRole('status')).toBeTruthy(); // "Claude está pensando"
    answer(askPath);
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
      service.sendMessage.mockResolvedValueOnce(askBoth).mockResolvedValueOnce(proposal);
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
      const content = service.sendMessage.mock.calls[1][0].at(-1)?.content;
      expect(content).toContain('/x/repo');
      expect(content).toContain('resumo.md');
    });

    it('a ordem inversa (opção e depois caminho) também continua uma vez só', async () => {
      await startAskingBoth();

      await userEvent.click(screen.getByRole('button', { name: 'relatorio.md' }));
      await validateRepo();

      expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
      expect(service.sendMessage).toHaveBeenCalledTimes(2);
      expect(service.sendMessage.mock.calls[1][0].at(-1)?.content).toContain('relatorio.md');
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
      .mockResolvedValueOnce({ ...askPath, needs: [], suggestions: ['toda segunda', 'todo dia'] })
      .mockResolvedValueOnce(proposal);
    renderPage();

    await type('quero um relatório');
    await userEvent.click(await screen.findByRole('button', { name: 'todo dia' }));

    expect(await screen.findByText('Revise antes de criar')).toBeTruthy();
    expect(service.sendMessage.mock.calls[1][0].at(-1)?.content).toBe('todo dia');
  });
});
