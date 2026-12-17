import { Plus } from 'lucide-react';
import { Button, Card, FormGrid, Muted, Select, Stack } from '../../../../../components/common';
import { missedRunPolicies, overlapPolicies, priorities } from '../../../../../data/triggerTypes';
import { useAutomations } from '../../../../../hooks/useAutomations';
import { useNextOccurrences } from '../../../../../hooks/useAutomation';
import type {
  AutomationDocument,
  AutomationPriority,
  MissedRunPolicy,
  OverlapPolicy,
} from '../../../../../types/automation';
import { newTrigger, withSettings } from '../../../../../utils/automationDraft';
import { formatDateTime } from '../../../../../utils/formatters';
import { TriggerEditor } from './TriggerEditor';
import { Occurrence, OccurrenceList } from './TriggersTab.styles';

interface TriggersTabProps {
  automationId: string | undefined;
  version: number | undefined;
  dirty: boolean;
  draft: AutomationDocument;
  onChange: (patch: Partial<AutomationDocument>) => void;
}

function timeZones(): string[] {
  try {
    return Intl.supportedValuesOf('timeZone');
  } catch {
    return [];
  }
}

export function TriggersTab({ automationId, version, dirty, draft, onChange }: TriggersTabProps) {
  const { automations } = useAutomations({});
  const { occurrences } = useNextOccurrences(automationId, version);
  const triggers = draft.triggers ?? [];
  const settings = draft.settings ?? {};
  const zones = timeZones();

  const setTrigger = (index: number, trigger: (typeof triggers)[number]) =>
    onChange({ triggers: triggers.map((t, i) => (i === index ? trigger : t)) });

  return (
    <Stack>
      <Card
        title="Gatilhos"
        actions={
          <Button size="sm" onClick={() => onChange({ triggers: [...triggers, newTrigger()] })}>
            <Plus size={14} /> Adicionar gatilho
          </Button>
        }
      >
        <Stack $gap={12}>
          {triggers.length === 0 && (
            <Muted>Nenhum gatilho. A automação precisa de ao menos um para ser ativada.</Muted>
          )}
          {triggers.map((trigger, index) => (
            <TriggerEditor
              key={trigger.id ?? index}
              trigger={trigger}
              automations={automations.filter((automation) => automation.id !== automationId)}
              timeZones={zones}
              onChange={(next) => setTrigger(index, next)}
              onRemove={() => onChange({ triggers: triggers.filter((_, i) => i !== index) })}
            />
          ))}
        </Stack>
      </Card>

      <Card title="Execuções perdidas, sobreposição e prioridade">
        <FormGrid $min={220}>
          <Select
            label="Se o computador estava desligado"
            value={settings.missedRunPolicy ?? 'RunOnce'}
            onChange={(event) =>
              onChange(
                withSettings(draft, { missedRunPolicy: event.target.value as MissedRunPolicy }),
              )
            }
            options={missedRunPolicies}
          />
          <Select
            label="Se a anterior ainda está rodando"
            value={settings.overlapPolicy ?? 'Skip'}
            onChange={(event) =>
              onChange(withSettings(draft, { overlapPolicy: event.target.value as OverlapPolicy }))
            }
            options={overlapPolicies}
          />
          <Select
            label="Prioridade na fila"
            value={settings.priority ?? 'Normal'}
            onChange={(event) =>
              onChange(withSettings(draft, { priority: event.target.value as AutomationPriority }))
            }
            options={priorities}
          />
        </FormGrid>
      </Card>

      <Card title="Próximas execuções">
        {!automationId ? (
          <Muted>Salve a automação para ver as próximas execuções calculadas.</Muted>
        ) : (
          <Stack $gap={8}>
            {dirty && <Muted>Salve as alterações para recalcular as próximas execuções.</Muted>}
            {occurrences.length === 0 ? (
              <Muted>Nenhuma execução prevista.</Muted>
            ) : (
              <OccurrenceList>
                {occurrences.slice(0, 5).map((occurrence) => (
                  <Occurrence key={`${occurrence.triggerId}-${occurrence.atUtc}`}>
                    <strong>{formatDateTime(occurrence.localAt)}</strong>
                    <Muted>{occurrence.timeZoneId}</Muted>
                  </Occurrence>
                ))}
              </OccurrenceList>
            )}
          </Stack>
        )}
      </Card>
    </Stack>
  );
}
