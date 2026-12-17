import { AxiosError, type AxiosResponse } from 'axios';
import { describe, expect, it } from 'vitest';
import { extractApiError, extractFieldErrors } from './apiError';

function axiosError(status: number, data: unknown) {
  return new AxiosError('x', 'ERR', undefined, undefined, { status, data } as AxiosResponse);
}

describe('extractApiError', () => {
  it('usa os erros por campo da validação', () => {
    const err = axiosError(400, {
      title: 'Um ou mais campos são inválidos.',
      errors: { Name: ['Nome obrigatório.'] },
    });
    expect(extractApiError(err)).toBe('Nome obrigatório.');
  });

  it('usa o detail de um erro de negócio', () => {
    expect(
      extractApiError(axiosError(409, { title: 'Conflito.', detail: 'Nome já existe.' })),
    ).toBe('Nome já existe.');
  });

  it('avisa quando a instância não responde', () => {
    expect(extractApiError(new AxiosError('x'))).toMatch(/instância/);
  });

  it('cai na mensagem genérica para erros desconhecidos', () => {
    expect(extractApiError(new Error('boom'))).toMatch(/inesperado/);
  });
});

describe('extractFieldErrors', () => {
  it('junta as mensagens por campo', () => {
    const err = axiosError(400, { errors: { Name: ['a', 'b'] } });
    expect(extractFieldErrors(err)).toEqual({ Name: 'a b' });
  });
});
