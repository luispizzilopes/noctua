import { isAxiosError } from 'axios';

const GENERIC = 'Ocorreu um erro inesperado. Tente novamente.';

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

// Normaliza o ProblemDetails do backend (title, detail e errors por campo) em uma mensagem.
export function extractApiError(err: unknown): string {
  if (isAxiosError(err)) {
    if (!err.response)
      return 'Não foi possível falar com o Noctua. Verifique se a instância está no ar.';

    const data = err.response.data as ProblemDetails | string | undefined;
    if (typeof data === 'string' && data.length > 0) return data;
    if (data && typeof data === 'object') {
      if (data.errors) {
        const messages = Object.values(data.errors).flat();
        if (messages.length > 0) return messages.join(' ');
      }
      if (data.detail) return data.detail;
      if (data.title) return data.title;
    }
    if (err.response.status === 401) return 'Token inválido ou expirado.';
    if (err.response.status === 404) return 'Recurso não encontrado.';
  }
  return GENERIC;
}

// Erros de validação por campo (400), para exibir junto ao formulário.
export function extractFieldErrors(err: unknown): Record<string, string> {
  if (!isAxiosError(err)) return {};
  const errors = (err.response?.data as ProblemDetails | undefined)?.errors;
  if (!errors) return {};
  return Object.fromEntries(Object.entries(errors).map(([field, msgs]) => [field, msgs.join(' ')]));
}

// Todas as mensagens de uma falha (validação por campo ou o detail), para listar na tela.
export function extractApiMessages(err: unknown): string[] {
  if (isAxiosError(err)) {
    const data = err.response?.data as ProblemDetails | undefined;
    if (data && typeof data === 'object' && data.errors) {
      const messages = Object.values(data.errors).flat();
      if (messages.length > 0) return messages;
    }
  }
  return [extractApiError(err)];
}
