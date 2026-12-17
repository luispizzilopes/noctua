import type { AutomationDocument, SettingsDocument, TriggerDocument } from '../types/automation';

export function emptyDocument(): AutomationDocument {
  return {
    name: '',
    description: null,
    tags: [],
    variables: [],
    modelProfileId: null,
    destination: null,
    settings: {
      taskCreationMode: 'PerRun',
      entryColumns: [],
      missedRunPolicy: 'RunOnce',
      overlapPolicy: 'Skip',
      priority: 'Normal',
      approvalDeadlineHours: null,
      maxRunsPerDay: null,
      maxCostPerMonth: null,
      createTaskWhenNoAction: false,
      itemSource: null,
    },
    steps: [],
    triggers: [],
  };
}

export function withSettings(
  document: AutomationDocument,
  patch: Partial<SettingsDocument>,
): AutomationDocument {
  return { ...document, settings: { ...document.settings, ...patch } };
}

export function isDirty(draft: AutomationDocument, baseline: AutomationDocument): boolean {
  return JSON.stringify(draft) !== JSON.stringify(baseline);
}

export function newTrigger(): TriggerDocument {
  return { schedule: { type: 'Manual' } };
}

// <input type="datetime-local"> trabalha no horário local; a API, em UTC.
export function utcToLocalInput(value: string | null | undefined): string {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export function localInputToUtc(value: string): string | null {
  if (!value) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}
