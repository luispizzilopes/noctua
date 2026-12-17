import { describe, expect, it } from 'vitest';
import {
  formatCost,
  formatDateTime,
  formatDuration,
  formatRelative,
  formatReset,
  formatTokens,
} from './formatters';

const now = new Date(2026, 11, 17, 12, 0, 0);

describe('formatDuration', () => {
  it('escolhe a unidade pelo tamanho', () => {
    expect(formatDuration(450)).toBe('450 ms');
    expect(formatDuration(12_000)).toBe('12 s');
    expect(formatDuration(125_000)).toBe('2 min 5 s');
    expect(formatDuration(3_600_000)).toBe('1 h');
    expect(formatDuration(5_400_000)).toBe('1 h 30 min');
  });
});

describe('formatTokens', () => {
  it('abrevia milhares e milhões', () => {
    expect(formatTokens(950)).toBe('950');
    expect(formatTokens(1500)).toBe('1,5 mil');
    expect(formatTokens(48_000)).toBe('48 mil');
    expect(formatTokens(2_300_000)).toBe('2,3 mi');
  });
});

describe('formatCost', () => {
  it('mostra traço quando não há custo', () => {
    expect(formatCost(null)).toBe('—');
  });
});

describe('formatDateTime', () => {
  it('usa hoje, amanhã e ontem', () => {
    expect(formatDateTime(new Date(2026, 11, 17, 14, 5), now)).toBe('hoje às 14:05');
    expect(formatDateTime(new Date(2026, 11, 18, 1, 0), now)).toBe('amanhã às 01:00');
    expect(formatDateTime(new Date(2026, 11, 16, 22, 10), now)).toBe('ontem às 22:10');
  });

  it('usa a data nos demais dias e inclui o ano quando é outro', () => {
    expect(formatDateTime(new Date(2026, 2, 12, 9, 0), now)).toBe('12/03 às 09:00');
    expect(formatDateTime(new Date(2025, 2, 12, 9, 0), now)).toBe('12/03/2025 às 09:00');
  });

  it('tolera valor vazio ou inválido', () => {
    expect(formatDateTime(null)).toBe('—');
    expect(formatDateTime('nada')).toBe('—');
  });
});

describe('formatRelative', () => {
  it('descreve passado e futuro', () => {
    expect(formatRelative(new Date(2026, 11, 17, 11, 55), now)).toBe('há 5 min');
    expect(formatRelative(new Date(2026, 11, 17, 14, 0), now)).toBe('em 2 h');
    expect(formatRelative(new Date(2026, 11, 14, 12, 0), now)).toBe('há 3 dias');
    expect(formatRelative(new Date(2026, 11, 17, 12, 0, 10), now)).toBe('agora');
  });
});

describe('formatReset', () => {
  it('conta o tempo até o reinício nas próximas 24 h e usa dia da semana depois', () => {
    expect(formatReset(new Date(2026, 11, 17, 12, 30), now)).toBe('em 30 min');
    expect(formatReset(new Date(2026, 11, 17, 15, 10), now)).toBe('em 3 h 10 min');
    expect(formatReset(new Date(2026, 11, 17, 17, 0), now)).toBe('em 5 h');
    expect(formatReset(new Date(2026, 11, 18, 9, 0), now)).toBe('em 21 h');
    expect(formatReset(new Date(2026, 11, 19, 9, 0), now)).toBe('sáb 09:00'); // 19/12/2026 é um sábado
  });

  it('trata passado e vazio', () => {
    expect(formatReset(new Date(2026, 11, 17, 11, 0), now)).toBe('agora');
    expect(formatReset(null)).toBe('—');
    expect(formatReset('nada')).toBe('—');
  });
});
