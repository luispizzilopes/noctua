import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  assistantService,
  type AssistantReply,
  type PathFacts,
} from '../services/assistant/assistantService';
import { useAssistantChat } from './useAssistantChat';

vi.mock('../services/assistant/assistantService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../services/assistant/assistantService')>()),
  assistantService: { sendMessage: vi.fn(), validatePath: vi.fn(), create: vi.fn() },
}));

const service = vi.mocked(assistantService);

const question = (message = 'Onde fica?'): AssistantReply => ({
  kind: 'question',
  message,
  suggestions: [],
  needs: [{ key: 'repo', label: 'Repositório', expects: 'Repository' }],
  proposal: null,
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
  beforeEach(() => vi.resetAllMocks());

  it('envia o histórico inteiro a cada turno e guarda a resposta', async () => {
    service.sendMessage
      .mockResolvedValueOnce(question('Pergunta 1'))
      .mockResolvedValueOnce(question('Pergunta 2'));
    const { result } = renderHook(() => useAssistantChat());

    await act(() => result.current.send('quero uma automação'));
    await act(() => result.current.send('no backend'));

    const secondCall = service.sendMessage.mock.calls[1][0];
    expect(secondCall.map((m) => [m.role, m.content])).toEqual([
      ['User', 'quero uma automação'],
      ['Assistant', 'Pergunta 1'],
      ['User', 'no backend'],
    ]);
    expect(result.current.messages).toHaveLength(4);
    expect(result.current.lastReply?.message).toBe('Pergunta 2');
  });

  it('inclui os caminhos validados nos turnos seguintes', async () => {
    service.validatePath.mockResolvedValue(facts);
    service.sendMessage.mockResolvedValue(question());
    const { result } = renderHook(() => useAssistantChat());

    await act(async () => {
      expect((await result.current.validatePath('repo', ' /x/repo ', 'Repository')).facts).toEqual(
        facts,
      );
    });
    expect(service.validatePath).toHaveBeenCalledWith('repo', '/x/repo', 'Repository');

    await act(() => result.current.send('continue'));
    expect(service.sendMessage.mock.calls[0][1]).toEqual([{ key: 'repo', path: '/x/repo' }]);
  });

  it('devolve o erro do caminho recusado sem guardá-lo', async () => {
    service.validatePath.mockRejectedValue(new Error('x'));
    const { result } = renderHook(() => useAssistantChat());

    await act(async () => {
      const outcome = await result.current.validatePath('repo', '/nao', undefined);
      expect(outcome.error).toBeTruthy();
    });

    expect(result.current.paths).toEqual({});
  });

  it('mantém a conversa e mostra o erro quando a resposta falha', async () => {
    service.sendMessage.mockRejectedValue(new Error('falhou'));
    const { result } = renderHook(() => useAssistantChat());

    let sent = true;
    await act(async () => {
      sent = await result.current.send('oi');
    });

    expect(sent).toBe(false);
    expect(result.current.error).toBeTruthy();
    expect(result.current.sending).toBe(false);
    expect(result.current.messages).toHaveLength(1);
  });

  it('cancelar aborta a chamada e remove a mensagem enviada', async () => {
    let signal: AbortSignal | undefined;
    service.sendMessage.mockImplementation(
      (_m, _p, s) =>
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

    act(() => result.current.cancel());
    await act(async () => {
      await pending;
    });

    expect(signal?.aborted).toBe(true);
    expect(result.current.messages).toHaveLength(0);
    expect(result.current.error).toBeNull();
  });

  it('avisa quando a conversa chega ao limite e recomeça do zero', async () => {
    service.sendMessage.mockResolvedValue(question());
    const { result } = renderHook(() => useAssistantChat());
    expect(result.current.limitReached).toBe(false);

    await act(() => result.current.send('a'.repeat(19_600)));
    expect(result.current.limitReached).toBe(true);

    act(() => result.current.reset());
    expect(result.current.messages).toHaveLength(0);
    expect(result.current.limitReached).toBe(false);
  });

  it('ignora mensagem vazia', async () => {
    const { result } = renderHook(() => useAssistantChat());
    await act(async () => {
      expect(await result.current.send('   ')).toBe(false);
    });
    expect(service.sendMessage).not.toHaveBeenCalled();
  });
});
