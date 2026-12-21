import type { PaginatedResult } from '../types/pagination';

// O servidor devolve no máximo 100 itens por página (PaginationParams.MaxPageSize).
export const MAX_PAGE_SIZE = 100;

/**
 * Lê todas as páginas de uma lista e junta num resultado só. Para o que a tela precisa ver por inteiro (coleções, cartões de um
 * quadro, listas em campos de escolha): sem isto, o que passasse de 100 itens sumiria sem aviso. As páginas seguintes vêm em
 * paralelo; o total vem da primeira resposta.
 */
export async function fetchAllPages<T>(
  fetchPage: (page: number, pageSize: number) => Promise<PaginatedResult<T>>,
): Promise<PaginatedResult<T>> {
  const first = await fetchPage(1, MAX_PAGE_SIZE);
  if (first.totalPages <= 1) return first;

  const rest = await Promise.all(
    Array.from({ length: first.totalPages - 1 }, (_, index) => fetchPage(index + 2, MAX_PAGE_SIZE)),
  );

  const items = [first, ...rest].flatMap((page) => page.items);
  return { ...first, items, page: 1, pageSize: items.length, totalPages: 1 };
}
