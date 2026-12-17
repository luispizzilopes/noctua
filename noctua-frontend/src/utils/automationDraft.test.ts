import { describe, expect, it } from 'vitest';
import {
  emptyDocument,
  isDirty,
  localInputToUtc,
  utcToLocalInput,
  withSettings,
} from './automationDraft';

describe('automationDraft', () => {
  it('detecta alterações em relação à base', () => {
    const base = emptyDocument();
    expect(isDirty({ ...base }, base)).toBe(false);
    expect(isDirty({ ...base, name: 'x' }, base)).toBe(true);
  });

  it('altera só as configurações pedidas', () => {
    const next = withSettings(emptyDocument(), { priority: 'High' });
    expect(next.settings?.priority).toBe('High');
    expect(next.settings?.overlapPolicy).toBe('Skip');
  });

  it('converte entre horário local e UTC sem perder o instante', () => {
    const utc = '2026-12-17T15:30:00.000Z';
    expect(localInputToUtc(utcToLocalInput(utc))).toBe(utc);
    expect(utcToLocalInput(null)).toBe('');
    expect(localInputToUtc('')).toBeNull();
  });
});
