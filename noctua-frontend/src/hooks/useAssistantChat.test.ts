import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  assistantService,
  type AssistantReply,
  type PathFacts,
} from '../services/assistant/assistantService';
import { conversation, exchange, message } from '../test/assistantFixtures';
import { useAssistantChat } from './useAssistantChat';

vi.mock('../services/assistant/assistantService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../services/assistant/assistantService')>()),
  assistantService: {
    get: vi.fn(),
    create: vi.fn(),
    remove: vi.fn(),
    sendMessage: vi.fn(),
    validatePath: vi.fn(),
    removePath: vi.fn(),
    discard: vi.fn(),
    apply: vi.fn(),
  },
}));

const service = vi.mocked(assistantService);

const question = (text = 'Onde fica?'): AssistantReply => ({
  kind: 'question',
  message: text,
  suggestions: [],
  needs: [{ key: 'repo', label: 'Repositório', expects: 'Repository' }],
  proposal: null,
});

const proposal = (text = 'Montei'): AssistantReply => ({
  kind: 'proposal',
  message: text,
  suggestions: [],
  needs: [],
  proposal: {
    fileContent: '{}',
    opensPullRequests: false,
    analysis: { analysisHash: 'h' } as never,
  },
});

const facts: PathFacts = {
  key: 'repo',
  path: '/x/repo',
  kind: 'Repository',
  name: 'repo',
  defaultBranch: 'main',
  projectFiles: [],
};

describe('useAssistantChat', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    service.create.mockResolvedValue(conversation());
    service.remove.mockResolvedValue(undefined);
  });

  it('cria a conversa na primeira mensagem e manda só o texto novo, com o alvo escolhido', async () => {
    service.sendMessage.mockResolvedValueOnce(exchange('quero uma automação', question('P1')));
    service.sendMessage.mockResolvedValueOnce(exchange('no backend', question('P2')));
    const { result } = renderHook(() => useAssistantChat(undefined, 'a1'));

    await act(() => result.current.send('quero uma automação'));
    await act(() => result.current.send('no backend'));

    expect(service.create).toHaveBeenCalledTimes(1);
    expect(service.create).toHaveBeenCalledWith('a1');
    expect(service.sendMessage.mock.calls[1][0]).toBe('c1');
    expect(service.sendMessage.mock.calls[1][1]).toBe('no backend');
    expect(result.current.messages).toHaveLength(4);
    expect(result.current.lastReply?.message).toBe('P2');
    expect(result.current.conversationId).toBe('c1');
  });

  it('abre uma conversa gravada pela rota com mensagens, caminhos e proposta pendente', async () => {
    service.get.mockResolvedValue(
      conversation({
        id: 'c9',
        paths: [facts],
        messages: [message('User', 'oi'), message('Assistant', 'Montei', proposal(), 'Pending')],
      }),
    );
    const { result } = renderHook(() => useAssistantChat('c9'));

    await waitFor(() => expect(result.current.messages).toHaveLength(2));
    expect(service.get).toHaveBeenCalledWith('c9');
    expect(result.current.paths.repo).toEqual(facts);
    expect(result.current.pendingProposal?.text).toBe('Montei');
  });

  it('proposta já aplicada, descartada ou substituída não é a pendente', async () => {
    service.get.mockResolvedValue(
      conversation({
        id: 'c9',
        messages: [
          message('Assistant', 'a', proposal('a'), 'Applied'),
          message('Assistant', 'b', proposal('b'), 'Superseded'),
          message('Assistant', 'c', proposal('c'), 'Discarded'),
        ],
      }),
    );
    const { result } = renderHook(() => useAssistantChat('c9'));

    await waitFor(() => expect(result.current.messages).toHaveLength(3));
    expect(result.current.pendingProposal).toBeNull();
  });

  it('uma proposta nova marca a anterior como substituída', async () => {
    service.sendMessage
      .mockResolvedValueOnce(exchange('crie', proposal('P1')))
      .mockResolvedValueOnce(exchange('ajuste', proposal('P2')));
    const { result } = renderHook(() => useAssistantChat());

    await act(() => result.current.send('crie'));
    await act(() => result.current.send('ajuste'));

    const states = result.current.messages
      .filter((m) => m.reply?.proposal)
      .map((m) => m.proposalState);
    expect(states).toEqual(['Superseded', 'Pending']);
    expect(result.current.pendingProposal?.text).toBe('P2');
  });

  it('quando o Claude deduz a automação, o alvo da conversa muda e a proposta de criação pendente fica substituída', async () => {
    service.sendMessage
      .mockResolvedValueOnce(exchange('crie um relatório', proposal('P1')))
      .mockResolvedValueOnce(
        exchange('na verdade mude o Preço do MacBook', question('Qual horário?'), [], {
          id: 'a1',
          name: 'Preço do MacBook',
        }),
      );
    const { result } = renderHook(() => useAssistantChat());

    await act(() => result.current.send('crie um relatório'));
    expect(result.current.conversation?.targetAutomationId).toBeNull();
    expect(result.current.pendingProposal?.text).toBe('P1');

    await act(() => result.current.send('na verdade mude o Preço do MacBook'));

    expect(result.current.conversation?.targetAutomationId).toBe('a1');
    expect(result.current.conversation?.targetAutomationName).toBe('Preço do MacBook');
    expect(result.current.pendingProposal).toBeNull();
  });

  it('valida o caminho dentro da conversa e o mantém', async () => {
    service.validatePath.mockResolvedValue(facts);
    const { result } = renderHook(() => useAssistantChat());

    await act(async () => {
      expect((await result.current.validatePath('repo', ' /x/repo ', 'Repository')).facts).toEqual(
        facts,
      );
    });

    expect(service.validatePath).toHaveBeenCalledWith('c1', 'repo', '/x/repo', 'Repository');
    expect(result.current.paths.repo).toEqual(facts);
  });

  it('devolve o erro do caminho recusado sem guardá-lo', async () => {
    service.validatePath.mockRejectedValue(new Error('x'));
    const { result } = renderHook(() => useAssistantChat());

    await act(async () => {
      expect((await result.current.validatePath('repo', '/nao', undefined)).error).toBeTruthy();
    });

    expect(result.current.paths).toEqual({});
  });

  it('mantém o erro e apaga a conversa criada só para o envio que falhou', async () => {
    service.sendMessage.mockRejectedValue(new Error('falhou'));
    const { result } = renderHook(() => useAssistantChat());

    let sent = true;
    await act(async () => {
      sent = await result.current.send('oi');
    });

    expect(sent).toBe(false);
    expect(result.current.error).toBeTruthy();
    expect(result.current.sending).toBe(false);
    expect(result.current.messages).toHaveLength(0);
    expect(service.remove).toHaveBeenCalledWith('c1');
    expect(result.current.conversationId).toBeNull();
  });

  it('cancelar aborta a chamada e remove a mensagem enviada', async () => {
    let signal: AbortSignal | undefined;
    service.sendMessage.mockImplementation(
      (_id, _text, _paths, s) =>
        new Promise((_resolve, reject) => {
          signal = s;
          s?.addEventListener('abort', () => reject(new Error('cancelado')));
        }),
    );
    const { result } = renderHook(() => useAssistantChat());

    let pending: Promise<boolean> | undefined;
    act(() => {
      pending = result.current.send('algo demorado');
    });
    await waitFor(() => expect(result.current.sending).toBe(true));
    await waitFor(() => expect(signal).toBeDefined());

    act(() => result.current.cancel());
    await act(async () => {
      await pending;
    });

    expect(signal?.aborted).toBe(true);
    expect(result.current.messages).toHaveLength(0);
    expect(result.current.error).toBeNull();
  });

  it('aplicar marca a proposta como aplicada e a conversa de criação passa a editar a automação criada', async () => {
    service.sendMessage.mockResolvedValue(exchange('crie', proposal()));
    service.apply.mockResolvedValue({ id: 'a7', definition: { name: 'Relatório' } } as never);
    const { result } = renderHook(() => useAssistantChat());
    await act(() => result.current.send('crie'));
    const pendingId = result.current.pendingProposal!.id;

    await act(async () => {
      expect(await result.current.applyProposal.execute(pendingId)).toMatchObject({ id: 'a7' });
    });

    expect(service.apply).toHaveBeenCalledWith('c1', pendingId, undefined);
    expect(result.current.pendingProposal).toBeNull();
    const applied = result.current.messages.find((m) => m.id === pendingId);
    expect(applied?.proposalState).toBe('Applied');
    expect(applied?.appliedAutomationId).toBe('a7');
    expect(result.current.conversation?.targetAutomationId).toBe('a7');
    expect(result.current.conversation?.targetAutomationName).toBe('Relatório');
  });

  it('recusa por já aplicada (409) recarrega a conversa do servidor', async () => {
    service.sendMessage.mockResolvedValue(exchange('crie', proposal()));
    const conflict = Object.assign(new Error('x'), {
      isAxiosError: true,
      response: { status: 409, data: { detail: 'Essa proposta já foi aplicada.' } },
    });
    service.apply.mockRejectedValue(conflict);
    const sent = exchange('crie', proposal());
    service.get.mockResolvedValue(
      conversation({
        messages: [
          sent.user,
          { ...sent.assistant, proposalState: 'Applied', appliedAutomationId: 'a1' },
        ],
      }),
    );
    const { result } = renderHook(() => useAssistantChat());
    await act(() => result.current.send('crie'));

    await act(async () => {
      expect(
        await result.current.applyProposal.execute(result.current.pendingProposal!.id),
      ).toBeNull();
    });

    await waitFor(() => expect(service.get).toHaveBeenCalledWith('c1'));
    await waitFor(() => expect(result.current.pendingProposal).toBeNull());
  });

  it('descartar fecha a proposta pendente', async () => {
    service.sendMessage.mockResolvedValue(exchange('crie', proposal()));
    const { result } = renderHook(() => useAssistantChat());
    await act(() => result.current.send('crie'));
    const pendingId = result.current.pendingProposal!.id;
    service.discard.mockResolvedValue({ ...message('Assistant', 'x'), proposalState: 'Discarded' });

    await act(() => result.current.discardProposal(pendingId));

    expect(service.discard).toHaveBeenCalledWith('c1', pendingId);
    expect(result.current.pendingProposal).toBeNull();
  });

  it('avisa quando a conversa chega ao limite', async () => {
    service.sendMessage.mockResolvedValue(exchange('a'.repeat(19_600), question()));
    const { result } = renderHook(() => useAssistantChat());
    expect(result.current.limitReached).toBe(false);

    await act(() => result.current.send('a'.repeat(19_600)));

    expect(result.current.limitReached).toBe(true);
  });

  it('ignora mensagem vazia', async () => {
    const { result } = renderHook(() => useAssistantChat());
    await act(async () => {
      expect(await result.current.send('   ')).toBe(false);
    });
    expect(service.sendMessage).not.toHaveBeenCalled();
  });
});
