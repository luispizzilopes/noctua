import { useState } from 'react';
import { History, RotateCcw } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  ListItem,
  Loading,
  Muted,
  Row,
  Select,
  Spacer,
  Stack,
  useToast,
} from '../../../../../components/common';
import {
  useAutomationVersions,
  useRestoreVersion,
  useVersionDiff,
} from '../../../../../hooks/useAutomationVersions';
import type {
  AutomationResponse,
  DiffEntry,
} from '../../../../../services/automation/automationService';
import { formatDateTime } from '../../../../../utils/formatters';
import { Before, After, DiffBox, FieldLine } from './VersionsTab.styles';

interface VersionsTabProps {
  automation: AutomationResponse;
  dirty: boolean;
  onRestored: (automation: AutomationResponse) => void;
}

// O backend envia cada valor como JSON; textos simples voltam sem as aspas.
function pretty(value: string): string {
  try {
    const parsed: unknown = JSON.parse(value);
    return typeof parsed === 'string' ? parsed : value;
  } catch {
    return value;
  }
}

const SCOPE_LABEL = {
  Automation: 'Automação',
  Step: 'Etapa',
  Link: 'Ligação',
  Trigger: 'Gatilho',
} as const;
const KIND_LABEL = { Added: 'adicionado', Removed: 'removido', Changed: 'alterado' } as const;
const KIND_TONE = { Added: 'ok', Removed: 'err', Changed: 'warn' } as const;

export function VersionsTab({ automation, dirty, onRestored }: VersionsTabProps) {
  const { versions, loading, error, reload } = useAutomationVersions(
    automation.id,
    automation.currentVersion,
  );
  const diff = useVersionDiff();
  const restore = useRestoreVersion();
  const toast = useToast();
  const [from, setFrom] = useState<number | null>(null);
  const [to, setTo] = useState<number | null>(null);
  const [entries, setEntries] = useState<DiffEntry[] | null>(null);
  const [restoring, setRestoring] = useState<number | null>(null);

  const options = versions.map((version) => ({
    value: String(version.number),
    label: `v${version.number} · ${formatDateTime(version.createdAtUtc)}${version.isCurrent ? ' (atual)' : ''}`,
  }));

  async function handleDiff() {
    if (from === null || to === null) return;
    const result = await diff.execute(automation.id, from, to);
    if (result) setEntries(result);
  }

  async function handleRestore() {
    if (restoring === null) return;
    const restored = await restore.execute(automation.id, restoring);
    if (restored) {
      toast.show(`Versão ${restoring} restaurada como v${restored.currentVersion}.`, 'success');
      setRestoring(null);
      setEntries(null);
      onRestored(restored);
      reload();
    }
  }

  return (
    <Stack>
      <Card title="Histórico de versões">
        {loading && <Loading />}
        <FormError message={error} />
        {!loading && versions.length === 0 && (
          <EmptyState
            title="Sem versões ainda"
            description="Cada alteração salva numa automação ativa gera uma nova versão (RN-A08)."
          />
        )}
        {versions.map((version) => (
          <ListItem key={version.number}>
            <History size={16} aria-hidden="true" />
            <strong>v{version.number}</strong>
            <Muted>{formatDateTime(version.createdAtUtc)}</Muted>
            {version.isCurrent && <Chip tone="accent">Atual</Chip>}
            <Spacer />
            {!version.isCurrent && (
              <Button
                size="sm"
                disabled={dirty}
                title={dirty ? 'Salve ou descarte as alterações antes de restaurar' : undefined}
                onClick={() => {
                  restore.reset();
                  setRestoring(version.number);
                }}
              >
                <RotateCcw size={13} /> Restaurar
              </Button>
            )}
          </ListItem>
        ))}
      </Card>

      {versions.length > 1 && (
        <Card title="Comparar versões">
          <Stack $gap={12}>
            <Row $wrap>
              <Select
                aria-label="De"
                value={from === null ? '' : String(from)}
                onChange={(event) =>
                  setFrom(event.target.value ? Number(event.target.value) : null)
                }
                options={[{ value: '', label: 'De…' }, ...options]}
              />
              <Select
                aria-label="Para"
                value={to === null ? '' : String(to)}
                onChange={(event) => setTo(event.target.value ? Number(event.target.value) : null)}
                options={[{ value: '', label: 'Para…' }, ...options]}
              />
              <Button
                loading={diff.loading}
                disabled={from === null || to === null || from === to}
                onClick={handleDiff}
              >
                Comparar
              </Button>
            </Row>
            <FormError message={diff.error} />
            {entries && entries.length === 0 && <Muted>Nenhuma diferença entre as versões.</Muted>}
            {entries?.map((entry, index) => (
              <DiffBox key={`${entry.scope}-${entry.id ?? index}-${entry.subject}`}>
                <Row $wrap $gap={8}>
                  <strong>{entry.subject}</strong>
                  <Chip tone="muted">{SCOPE_LABEL[entry.scope]}</Chip>
                  <Chip tone={KIND_TONE[entry.kind]}>{KIND_LABEL[entry.kind]}</Chip>
                </Row>
                {entry.fields.map((field) => (
                  <FieldLine key={field.field}>
                    <code>{field.field}</code>
                    {field.before !== null && <Before>{pretty(field.before)}</Before>}
                    {field.after !== null && <After>{pretty(field.after)}</After>}
                  </FieldLine>
                ))}
              </DiffBox>
            ))}
          </Stack>
        </Card>
      )}

      {restoring !== null && (
        <ConfirmDialog
          title="Restaurar versão"
          confirmLabel="Restaurar"
          loading={restore.loading}
          error={restore.error}
          onConfirm={handleRestore}
          onCancel={() => setRestoring(null)}
        >
          Restaurar a versão {restoring}? Será criada uma nova versão com esse conteúdo, que vale a
          partir da próxima execução (RN-A09).
        </ConfirmDialog>
      )}
    </Stack>
  );
}
