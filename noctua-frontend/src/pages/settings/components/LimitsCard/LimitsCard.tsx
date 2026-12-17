import { useEffect, useState, type FormEvent } from 'react';
import {
  Button,
  Card,
  FormError,
  FormGrid,
  Input,
  Loading,
  Select,
  Stack,
  Toggle,
  useToast,
} from '../../../../components/common';
import { useBoards } from '../../../../hooks/useBoards';
import { useTodoLists } from '../../../../hooks/useTodoLists';
import { useSaveSettings, useSettings } from '../../../../hooks/useSettings';
import type {
  DigestDestinationKind,
  LimitsSettings,
  SettingsPayload,
} from '../../../../services/settings/settingsService';
import { Section, SwitchRow } from './LimitsCard.styles';

const LIMIT_FIELDS: { key: keyof LimitsSettings; label: string; hint?: string }[] = [
  {
    key: 'maxConcurrentRuns',
    label: 'Execuções simultâneas',
    hint: 'As demais esperam na fila (RN-L01).',
  },
  { key: 'minIntervalMinutes', label: 'Intervalo mínimo entre execuções (min)' },
  { key: 'maxRetries', label: 'Tentativas por falha temporária' },
  { key: 'failuresToSuspend', label: 'Falhas seguidas para suspender' },
  { key: 'maxItemsPerRepeat', label: 'Itens por repetição' },
  { key: 'maxRedoCount', label: 'Refazer por etapa' },
  { key: 'approvalDeadlineHours', label: 'Prazo de aprovação (h)' },
];

function timeZones(): string[] {
  try {
    return Intl.supportedValuesOf('timeZone');
  } catch {
    return [];
  }
}

// Limites, retenção, horário de silêncio, resumo diário e alertas do sistema. O backend recebe o
// documento completo, então tudo o que não é editado aqui (ex.: destino do resumo) volta como veio.
export function LimitsCard() {
  const { settings, loading, error, setSettings } = useSettings();
  const save = useSaveSettings();
  const toast = useToast();
  const { boards } = useBoards();
  const { lists } = useTodoLists();
  const [draft, setDraft] = useState<SettingsPayload | null>(null);

  useEffect(() => {
    if (settings) setDraft(settings);
  }, [settings]);

  if (loading || !draft) {
    return (
      <Card title="Limites e preferências">
        {loading ? <Loading /> : <FormError message={error} />}
      </Card>
    );
  }

  const set = (patch: Partial<SettingsPayload>) => setDraft({ ...draft, ...patch });
  const setLimit = (key: keyof LimitsSettings, value: number) =>
    set({ limits: { ...draft.limits, [key]: value } });

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!draft) return;
    const saved = await save.execute(draft);
    if (saved) {
      setSettings(saved);
      toast.show('Configurações salvas.', 'success');
    }
  }

  return (
    <Card title="Limites e preferências">
      <form onSubmit={handleSubmit}>
        <Stack $gap={20}>
          <Section>
            <legend>Geral</legend>
            <FormGrid>
              <Input
                label="Fuso horário"
                list="timezones"
                value={draft.timeZoneId}
                onChange={(e) => set({ timeZoneId: e.target.value })}
              />
              <datalist id="timezones">
                {timeZones().map((zone) => (
                  <option key={zone} value={zone} />
                ))}
              </datalist>
              <Input
                label="Nome do autor"
                value={draft.authorName ?? ''}
                onChange={(e) => set({ authorName: e.target.value || null })}
                hint="Aparece nos arquivos exportados."
              />
            </FormGrid>
            <SwitchRow>
              <Toggle
                label="Alertas do sistema"
                checked={draft.osAlerts}
                onChange={(osAlerts) => set({ osAlerts })}
              />
              Alertas do sistema operacional quando a interface está fechada
            </SwitchRow>
          </Section>

          <Section>
            <legend>Limites</legend>
            <FormGrid $min={220}>
              {LIMIT_FIELDS.map(({ key, label, hint }) => (
                <Input
                  key={key}
                  label={label}
                  type="number"
                  min={0}
                  value={draft.limits[key]}
                  hint={hint}
                  onChange={(e) => setLimit(key, Number(e.target.value))}
                />
              ))}
            </FormGrid>
          </Section>

          <Section>
            <legend>Retenção</legend>
            <FormGrid>
              <Input
                label="Logs completos (dias)"
                type="number"
                min={1}
                value={draft.retention.logDays}
                onChange={(e) =>
                  set({ retention: { ...draft.retention, logDays: Number(e.target.value) } })
                }
                hint="Resumos e resultados finais ficam sem prazo."
              />
              <Input
                label="Notificações (dias)"
                type="number"
                min={1}
                value={draft.retention.notificationDays}
                onChange={(e) =>
                  set({
                    retention: { ...draft.retention, notificationDays: Number(e.target.value) },
                  })
                }
              />
            </FormGrid>
          </Section>

          <Section>
            <legend>Horário de silêncio</legend>
            <SwitchRow>
              <Toggle
                label="Horário de silêncio"
                checked={draft.quietHours.enabled}
                onChange={(enabled) => set({ quietHours: { ...draft.quietHours, enabled } })}
              />
              Silenciar avisos no período
            </SwitchRow>
            <FormGrid>
              <Input
                label="Início"
                type="time"
                value={draft.quietHours.start}
                disabled={!draft.quietHours.enabled}
                onChange={(e) =>
                  set({ quietHours: { ...draft.quietHours, start: e.target.value } })
                }
              />
              <Input
                label="Fim"
                type="time"
                value={draft.quietHours.end}
                disabled={!draft.quietHours.enabled}
                onChange={(e) => set({ quietHours: { ...draft.quietHours, end: e.target.value } })}
              />
            </FormGrid>
          </Section>

          <Section>
            <legend>Resumo diário</legend>
            <SwitchRow>
              <Toggle
                label="Resumo diário"
                checked={draft.dailyDigest.enabled}
                onChange={(enabled) => set({ dailyDigest: { ...draft.dailyDigest, enabled } })}
              />
              Gerar um resumo por dia na central de notificações
            </SwitchRow>
            <FormGrid>
              <Input
                label="Horário"
                type="time"
                value={draft.dailyDigest.time}
                disabled={!draft.dailyDigest.enabled}
                onChange={(e) =>
                  set({ dailyDigest: { ...draft.dailyDigest, time: e.target.value } })
                }
              />
              <Select
                label="Também como tarefa em"
                disabled={!draft.dailyDigest.enabled}
                value={
                  draft.dailyDigest.destinationKind && draft.dailyDigest.destinationId
                    ? `${draft.dailyDigest.destinationKind}:${draft.dailyDigest.destinationId}`
                    : ''
                }
                onChange={(e) => {
                  const [kind, destId] = e.target.value.split(':');
                  set({
                    dailyDigest: {
                      ...draft.dailyDigest,
                      destinationKind: e.target.value ? (kind as DigestDestinationKind) : null,
                      destinationId: e.target.value ? destId : null,
                    },
                  });
                }}
                options={[
                  { value: '', label: 'Só na central de notificações' },
                  ...boards.map((b) => ({ value: `Board:${b.id}`, label: `Quadro · ${b.name}` })),
                  ...lists.map((l) => ({ value: `TodoList:${l.id}`, label: `Lista · ${l.name}` })),
                ]}
              />
            </FormGrid>
          </Section>

          <FormError message={save.error} />
          <div>
            <Button type="submit" variant="primary" loading={save.loading}>
              Salvar configurações
            </Button>
          </div>
        </Stack>
      </form>
    </Card>
  );
}
