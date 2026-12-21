import { describe, expect, it, vi } from 'vitest';
import type { PaginatedResult } from '../types/pagination';
import { fetchAllPages, MAX_PAGE_SIZE } from './pagination';

const page = (n: number, totalPages: number, items: number[]): PaginatedResult<number> => ({
  items,
  totalCount: 250,
  page: n,
  pageSize: MAX_PAGE_SIZE,
  totalPages,
});

describe('fetchAllPages', () => {
  it('com uma página só, não pede mais nada', async () => {
    const fetchPage = vi.fn().mockResolvedValue(page(1, 1, [1, 2]));

    const result = await fetchAllPages(fetchPage);

    expect(fetchPage).toHaveBeenCalledTimes(1);
    expect(fetchPage).toHaveBeenCalledWith(1, MAX_PAGE_SIZE);
    expect(result.items).toEqual([1, 2]);
  });

  it('passando de 100, busca as demais páginas e junta tudo na ordem', async () => {
    const fetchPage = vi.fn(async (n: number) =>
      page(n, 3, n === 1 ? [1, 2] : n === 2 ? [3, 4] : [5]),
    );

    const result = await fetchAllPages(fetchPage);

    expect(fetchPage.mock.calls.map(([n]) => n)).toEqual([1, 2, 3]);
    expect(result.items).toEqual([1, 2, 3, 4, 5]);
    expect(result.totalCount).toBe(250);
    expect(result.totalPages).toBe(1);
  });

  it('falha se uma das páginas falhar, em vez de devolver a lista cortada', async () => {
    const fetchPage = vi.fn(async (n: number) => {
      if (n === 2) throw new Error('rede');
      return page(n, 2, [n]);
    });

    await expect(fetchAllPages(fetchPage)).rejects.toThrow('rede');
  });
});
