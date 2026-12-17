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

const instance = vi.hoisted(() => ({ ready: true }));
vi.mock('../../contexts/InstanceContext', () => ({
  useInstance: () => ({
    status: { claudeCode: { ready: instance.ready, message: instance.ready ? null : 'Sem login' } },
  }),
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
  });

  it('mostra exemplos e avisa do consumo', () => {
    renderPage();
    expect(screen.getByText('O que você quer automatizar?')).toBeTruthy();
    expect(screen.getByText(/consome um pouco do seu uso/)).toBeTruthy();
    expect(
      screen.getAllByRole('button').some((b) => /pasta Downloads/.test(b.textContent ?? '')),
    ).toBe(true);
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
});
