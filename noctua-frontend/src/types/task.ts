import type { TaskRunState } from './automation';

export type TaskArtifactKind = 'Link' | 'File' | 'PullRequest';

export interface TaskArtifact {
  kind: TaskArtifactKind;
  label: string;
  target: string;
}

export interface TaskRecurrence {
  atUtc: string;
  runId: string | null;
}

export type { TaskRunState };
