import { useState, type FormEvent } from 'react';
import { Archive, Plus, Trash2 } from 'lucide-react';
import {
  Button,
  FormError,
  FormGrid,
  Input,
  Modal,
  Muted,
  Row,
  Select,
  Stack,
  TagsInput,
  Textarea,
} from '../../common';
import type { TaskKind } from '../../../services/task/taskService';
import type { TaskRunState } from '../../../types/automation';
import type { TaskArtifact, TaskArtifactKind, TaskRecurrence } from '../../../types/task';
import { localInputToUtc, utcToLocalInput } from '../../../utils/automationDraft';
import { formatDateTime } from '../../../utils/formatters';
import { TaskActionsPanel } from './TaskActionsPanel';
import { ArtifactRow, Footer, Section } from './TaskDetailModal.styles';

export interface TaskContent {
  id: string;
  title: string;
  summary: string | null;
  labels: string[];
  date: string | null;
  artifacts: TaskArtifact[];
  runState: TaskRunState | null;
  automationId: string | null;
  runId: string | null;
  recurrences: TaskRecurrence[];
}

export interface TaskPayload {
  title: string;
  summary: string | null;
  labels: string[];
  date: string | null;
  artifacts: TaskArtifact[];
}

interface TaskDetailModalProps {
  kind: TaskKind;
  task: TaskContent;
  saving: boolean;
  error: string | null;
  onSave: (payload: TaskPayload) => void;
  onDelete: () => void;
  onArchive?: () => void;
  onChanged: () => void;
  onClose: () => void;
}

const KIND_OPTIONS: { value: TaskArtifactKind; label: string }[] = [
  { value: 'Link', label: 'Link' },
  { value: 'File', label: 'Arquivo' },
  { value: 'PullRequest', label: 'Pull request' },
];

// Detalhe e edição de uma tarefa (cartão ou item de TODO): conteúdo e ações a partir dela (RN-K07, RN-K11).
export function TaskDetailModal({
  kind,
  task,
  saving,
  error,
  onSave,
  onDelete,
  onArchive,
  onChanged,
  onClose,
}: TaskDetailModalProps) {
  const [title, setTitle] = useState(task.title);
  const [summary, setSummary] = useState(task.summary ?? '');
  const [labels, setLabels] = useState(task.labels);
  const [date, setDate] = useState(utcToLocalInput(task.date));
  const [artifacts, setArtifacts] = useState(task.artifacts);

  const setArtifact = (index: number, patch: Partial<TaskArtifact>) =>
    setArtifacts(
      artifacts.map((artifact, i) => (i === index ? { ...artifact, ...patch } : artifact)),
    );

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({
      title: title.trim(),
      summary: summary.trim() || null,
      labels,
      date: localInputToUtc(date),
      artifacts: artifacts.filter((artifact) => artifact.target.trim()),
    });
  }

  const linked = task.runId !== null || task.automationId !== null;

  return (
    <Modal title="Tarefa" onClose={onClose} wide>
      <form onSubmit={handleSubmit}>
        <Stack $gap={14}>
          <Input
            label="Título"
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            required
          />
          <Textarea
            label="Resumo"
            value={summary}
            onChange={(event) => setSummary(event.target.value)}
          />
          <FormGrid>
            <TagsInput label="Etiquetas" tags={labels} onChange={setLabels} />
            <Input
              label="Data"
              type="datetime-local"
              value={date}
              onChange={(event) => setDate(event.target.value)}
            />
          </FormGrid>

          <Stack $gap={8}>
            <strong>Artefatos</strong>
            {artifacts.length === 0 && <Muted>Nenhum artefato.</Muted>}
            {artifacts.map((artifact, index) => (
              <ArtifactRow key={index}>
                <Select
                  aria-label="Tipo"
                  value={artifact.kind}
                  onChange={(event) =>
                    setArtifact(index, { kind: event.target.value as TaskArtifactKind })
                  }
                  options={KIND_OPTIONS}
                />
                <Input
                  aria-label="Rótulo"
                  placeholder="rótulo"
                  value={artifact.label}
                  onChange={(event) => setArtifact(index, { label: event.target.value })}
                />
                <Input
                  aria-label="Destino"
                  placeholder="URL ou caminho"
                  value={artifact.target}
                  onChange={(event) => setArtifact(index, { target: event.target.value })}
                />
                <Button
                  size="sm"
                  variant="danger"
                  aria-label="Remover artefato"
                  onClick={() => setArtifacts(artifacts.filter((_, i) => i !== index))}
                >
                  <Trash2 size={13} />
                </Button>
              </ArtifactRow>
            ))}
            <div>
              <Button
                size="sm"
                onClick={() =>
                  setArtifacts([...artifacts, { kind: 'Link', label: '', target: '' }])
                }
              >
                <Plus size={13} /> Adicionar artefato
              </Button>
            </div>
          </Stack>

          {task.recurrences.length > 0 && (
            <Muted>
              Reapareceu {task.recurrences.length} {task.recurrences.length === 1 ? 'vez' : 'vezes'}{' '}
              (RN-K10):{' '}
              {task.recurrences.map((recurrence) => formatDateTime(recurrence.atUtc)).join(', ')}
            </Muted>
          )}

          <FormError message={error} />
          <Footer>
            <Row $gap={8} $wrap>
              {onArchive && (
                <Button onClick={onArchive}>
                  <Archive size={13} /> Arquivar
                </Button>
              )}
              <Button variant="danger" onClick={onDelete}>
                <Trash2 size={13} /> Excluir
              </Button>
            </Row>
            <Row $gap={8} $wrap>
              <Button onClick={onClose}>Fechar</Button>
              <Button type="submit" variant="primary" loading={saving} disabled={!title.trim()}>
                Salvar
              </Button>
            </Row>
          </Footer>
        </Stack>
      </form>

      {linked && (
        <Section>
          <strong>Ações</strong>
          <TaskActionsPanel
            kind={kind}
            id={task.id}
            runState={task.runState}
            onChanged={onChanged}
          />
        </Section>
      )}
    </Modal>
  );
}
