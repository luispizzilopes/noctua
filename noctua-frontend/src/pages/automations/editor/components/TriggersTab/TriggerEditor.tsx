import { Plus, Trash2 } from 'lucide-react';
import { Button, Chip, FormGrid, Input, Select, Stack } from '../../../../../components/common';
import { daysOfWeek, triggerTypeOptions } from '../../../../../data/triggerTypes';
import type { AutomationSummaryResponse } from '../../../../../services/automation/automationService';
import type {
  DayOfWeek,
  Schedule,
  StatusConditionValue,
  TriggerDocument,
  TriggerType,
} from '../../../../../types/automation';
import { localInputToUtc, utcToLocalInput } from '../../../../../utils/automationDraft';
import { DayButton, DaysRow, TimeRow, TriggerBox } from './TriggersTab.styles';

interface TriggerEditorProps {
  trigger: TriggerDocument;
  automations: AutomationSummaryResponse[];
  timeZones: string[];
  onChange: (trigger: TriggerDocument) => void;
  onRemove: () => void;
}

const STATUS_OPTIONS: { value: StatusConditionValue; label: string }[] = [
  { value: 'Success', label: 'terminar com sucesso' },
  { value: 'Failure', label: 'falhar' },
  { value: 'NothingFound', label: 'não encontrar nada' },
];

const numberOrNull = (value: string) => (value === '' ? null : Number(value));

function defaultSchedule(type: TriggerType): Schedule {
  switch (type) {
    case 'Interval':
      return { type, everyMinutes: 60 };
    case 'FixedTimes':
      return { type, times: ['09:00'] };
    case 'Cron':
      return { type, cronExpression: '0 9 * * *' };
    case 'Chained':
      return { type, chainCondition: { kind: 'Status', status: 'Success' } };
    default:
      return { type };
  }
}

export function TriggerEditor({
  trigger,
  automations,
  timeZones,
  onChange,
  onRemove,
}: TriggerEditorProps) {
  const schedule = trigger.schedule;
  const setSchedule = (patch: Partial<Schedule>) =>
    onChange({ ...trigger, schedule: { ...schedule, ...patch } });
  const times = schedule.times ?? [];
  const selectedDays = schedule.daysOfWeek ?? [];

  const toggleDay = (day: DayOfWeek) =>
    setSchedule({
      daysOfWeek: selectedDays.includes(day)
        ? selectedDays.filter((d) => d !== day)
        : [...selectedDays, day],
    });

  const showDays = schedule.type === 'Interval' || schedule.type === 'FixedTimes';

  return (
    <TriggerBox>
      <FormGrid $min={220}>
        <Select
          label="Tipo de gatilho"
          value={schedule.type}
          onChange={(event) =>
            onChange({ ...trigger, schedule: defaultSchedule(event.target.value as TriggerType) })
          }
          options={triggerTypeOptions}
        />
        <div />
      </FormGrid>

      {schedule.type === 'Interval' && (
        <FormGrid>
          <Input
            label="A cada (minutos)"
            type="number"
            min={1}
            value={schedule.everyMinutes ?? ''}
            onChange={(event) => setSchedule({ everyMinutes: numberOrNull(event.target.value) })}
          />
          <Input
            label="Janela: início"
            type="time"
            value={schedule.windowStart ?? ''}
            onChange={(event) => setSchedule({ windowStart: event.target.value || null })}
          />
          <Input
            label="Janela: fim"
            type="time"
            value={schedule.windowEnd ?? ''}
            onChange={(event) => setSchedule({ windowEnd: event.target.value || null })}
          />
        </FormGrid>
      )}

      {schedule.type === 'FixedTimes' && (
        <Stack $gap={8}>
          <span>Horários</span>
          {times.map((time, index) => (
            <TimeRow key={index}>
              <Input
                aria-label={`Horário ${index + 1}`}
                type="time"
                value={time}
                onChange={(event) =>
                  setSchedule({
                    times: times.map((t, i) => (i === index ? event.target.value : t)),
                  })
                }
              />
              <Button
                size="sm"
                variant="danger"
                aria-label="Remover horário"
                onClick={() => setSchedule({ times: times.filter((_, i) => i !== index) })}
              >
                <Trash2 size={14} />
              </Button>
            </TimeRow>
          ))}
          <div>
            <Button size="sm" onClick={() => setSchedule({ times: [...times, '09:00'] })}>
              <Plus size={14} /> Adicionar horário
            </Button>
          </div>
        </Stack>
      )}

      {schedule.type === 'OneTime' && (
        <Input
          label="Data e hora"
          type="datetime-local"
          value={utcToLocalInput(schedule.runAtUtc)}
          onChange={(event) => setSchedule({ runAtUtc: localInputToUtc(event.target.value) })}
        />
      )}

      {schedule.type === 'Cron' && (
        <Input
          label="Expressão cron"
          value={schedule.cronExpression ?? ''}
          onChange={(event) => setSchedule({ cronExpression: event.target.value })}
          hint="Cinco campos: minuto hora dia-do-mês mês dia-da-semana."
        />
      )}

      {schedule.type === 'Chained' && (
        <FormGrid>
          <Select
            label="Depois da automação"
            value={schedule.sourceAutomationId ?? ''}
            onChange={(event) => setSchedule({ sourceAutomationId: event.target.value || null })}
            options={[
              { value: '', label: 'Escolha…' },
              ...automations.map((automation) => ({
                value: automation.id,
                label: automation.name,
              })),
            ]}
          />
          <Select
            label="Quando ela"
            value={schedule.chainCondition?.status ?? 'Success'}
            onChange={(event) =>
              setSchedule({
                chainCondition: {
                  kind: 'Status',
                  status: event.target.value as StatusConditionValue,
                },
              })
            }
            options={STATUS_OPTIONS}
          />
        </FormGrid>
      )}

      {schedule.type === 'Manual' && <Chip>Só executa quando você pedir (Executar agora).</Chip>}

      {showDays && (
        <Stack $gap={6}>
          <span>Dias da semana</span>
          <DaysRow>
            {daysOfWeek.map((day) => (
              <DayButton
                key={day.value}
                type="button"
                $active={selectedDays.includes(day.value)}
                aria-pressed={selectedDays.includes(day.value)}
                onClick={() => toggleDay(day.value)}
              >
                {day.label}
              </DayButton>
            ))}
          </DaysRow>
        </Stack>
      )}

      <FormGrid $min={180}>
        <Input
          label="Vigência: início"
          type="datetime-local"
          value={utcToLocalInput(trigger.startsAtUtc)}
          onChange={(event) =>
            onChange({ ...trigger, startsAtUtc: localInputToUtc(event.target.value) })
          }
        />
        <Input
          label="Vigência: fim"
          type="datetime-local"
          value={utcToLocalInput(trigger.endsAtUtc)}
          onChange={(event) =>
            onChange({ ...trigger, endsAtUtc: localInputToUtc(event.target.value) })
          }
        />
        <Input
          label="Máximo de execuções"
          type="number"
          min={1}
          value={trigger.maxRuns ?? ''}
          onChange={(event) => onChange({ ...trigger, maxRuns: numberOrNull(event.target.value) })}
        />
        <Input
          label="Fuso do gatilho"
          list="trigger-timezones"
          value={trigger.timeZoneId ?? ''}
          placeholder="Padrão da instância"
          onChange={(event) => onChange({ ...trigger, timeZoneId: event.target.value || null })}
        />
        <datalist id="trigger-timezones">
          {timeZones.map((zone) => (
            <option key={zone} value={zone} />
          ))}
        </datalist>
      </FormGrid>

      <div>
        <Button size="sm" variant="danger" onClick={onRemove}>
          <Trash2 size={14} /> Remover gatilho
        </Button>
      </div>
    </TriggerBox>
  );
}
