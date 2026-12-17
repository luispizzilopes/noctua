import type { Tone } from '../components/common';
import type { AutomationStatus } from '../types/automation';

export const automationStatuses: Record<AutomationStatus, { label: string; tone: Tone }> = {
  Draft: { label: 'Rascunho', tone: 'muted' },
  Active: { label: 'Ativa', tone: 'ok' },
  Paused: { label: 'Pausada', tone: 'warn' },
  Suspended: { label: 'Suspensa por erro', tone: 'err' },
  Archived: { label: 'Arquivada', tone: 'muted' },
};
