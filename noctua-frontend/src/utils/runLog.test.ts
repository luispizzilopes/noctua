import { describe, expect, it } from 'vitest';
import type { LogEntry } from '../types/run';
import { describeEntry, firstPageToLoad, mergeEntries } from './runLog';

const entry = (n: number, type = 'text'): LogEntry => ({
  timestamp: `2026-12-17T10:00:${String(n).padStart(2, '0')}Z`,
  stepRunId: 's1',
  attempt: 1,
  type,
  payload: { text: `linha ${n}` },
});

describe('mergeEntries', () => {
  it('acrescenta só as linhas novas', () => {
    const first = mergeEntries([], [entry(1), entry(2)]);
    const second = mergeEntries(first.entries, [entry(2), entry(3)]);
    expect(second.entries.map((e) => e.payload.text)).toEqual(['linha 1', 'linha 2', 'linha 3']);
    expect(second.trimmed).toBe(false);
  });

  it('mantém só as mais recentes acima do limite', () => {
    const many = Array.from({ length: 12 }, (_, i) => entry(i));
    const result = mergeEntries([], many, 5);
    expect(result.entries).toHaveLength(5);
    expect(result.entries[0].payload.text).toBe('linha 7');
    expect(result.trimmed).toBe(true);
  });

  it('devolve a mesma lista quando não há nada novo', () => {
    const list = [entry(1)];
    expect(mergeEntries(list, [entry(1)]).entries).toBe(list);
  });
});

describe('firstPageToLoad', () => {
  it('carrega tudo quando cabe e só o fim quando não cabe', () => {
    expect(firstPageToLoad(500)).toBe(1);
    expect(firstPageToLoad(2000)).toBe(1);
    expect(firstPageToLoad(5000)).toBe(31);
  });
});

describe('describeEntry', () => {
  it('descreve os tipos conhecidos', () => {
    expect(
      describeEntry({ ...entry(1, 'tool-use'), payload: { toolName: 'Read', target: 'a.ts' } }),
    ).toBe('Read a.ts');
    expect(
      describeEntry({ ...entry(1, 'blocked'), payload: { toolName: 'Bash', target: 'rm -rf' } }),
    ).toBe('Bloqueado: Bash rm -rf');
    expect(
      describeEntry({
        ...entry(1, 'step-started'),
        payload: { step: 'pesquisa', attempt: 2, item: null },
      }),
    ).toBe('Etapa pesquisa iniciada · tentativa 2');
    expect(
      describeEntry({
        ...entry(1, 'model'),
        payload: { model: 'sonnet', fallback: null, profile: 'Equilibrado' },
      }),
    ).toBe('Modelo sonnet · perfil Equilibrado');
    expect(describeEntry({ ...entry(1, 'desconhecido'), payload: {} })).toBe('desconhecido');
  });
});
