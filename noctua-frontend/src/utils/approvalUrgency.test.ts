import { describe, expect, it } from 'vitest';
import { approvalUrgency } from './approvalUrgency';

const NOW = new Date('2026-12-22T12:00:00Z');
const at = (hours: number) => new Date(NOW.getTime() + hours * 3_600_000).toISOString();

describe('approvalUrgency', () => {
  it('classifica pelo tempo que falta', () => {
    expect(approvalUrgency(at(-1), NOW)).toBe('overdue');
    expect(approvalUrgency(at(0), NOW)).toBe('overdue');
    expect(approvalUrgency(at(0.5), NOW)).toBe('soon');
    expect(approvalUrgency(at(1), NOW)).toBe('soon');
    expect(approvalUrgency(at(3), NOW)).toBe('today');
    expect(approvalUrgency(at(6), NOW)).toBe('today');
    expect(approvalUrgency(at(6.1), NOW)).toBe('normal');
    expect(approvalUrgency(at(24), NOW)).toBe('normal');
  });
});
