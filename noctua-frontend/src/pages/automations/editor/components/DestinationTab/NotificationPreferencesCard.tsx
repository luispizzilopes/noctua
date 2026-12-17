import { useEffect } from 'react';
import {
  Card,
  Chip,
  FormError,
  ListItem,
  Loading,
  Muted,
  Row,
  Select,
  Spacer,
  Stack,
  Toggle,
  useToast,
} from '../../../../../components/common';
import { notificationPriorities, notificationTypes } from '../../../../../data/notificationTypes';
import {
  useAutomationNotificationMutations,
  useAutomationNotificationSettings,
} from '../../../../../hooks/useAutomationNotifications';
import type {
  NotificationMuteMode,
  NotificationType,
} from '../../../../../services/automation/automationNotificationService';
import { formatDateTime } from '../../../../../utils/formatters';

const MUTE_OPTIONS: { value: NotificationMuteMode; label: string }[] = [
  { value: 'Off', label: 'Não silenciar' },
  { value: 'OneHour', label: 'Silenciar por 1 hora' },
  { value: 'OneDay', label: 'Silenciar por 1 dia' },
  { value: 'UntilReactivated', label: 'Silenciar até eu reativar' },
];

// Quais avisos a automação gera (alta prioridade não desliga, só silencia: RN-N06) e silêncio por período (RN-N09).
export function NotificationPreferencesCard({ automationId }: { automationId: string }) {
  const { settings, loading, error, setSettings } = useAutomationNotificationSettings(automationId);
  const { updatePreferences, mute } = useAutomationNotificationMutations();
  const toast = useToast();

  // Troca de automação: descarta o que sobrou da outra.
  useEffect(() => {
    updatePreferences.reset();
    mute.reset();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [automationId]);

  async function toggle(type: NotificationType, enabled: boolean) {
    const updated = await updatePreferences.execute(automationId, { [type]: enabled });
    if (updated) setSettings(updated);
    else toast.show(updatePreferences.error ?? 'Não foi possível alterar.', 'error');
  }

  async function handleMute(mode: NotificationMuteMode) {
    const updated = await mute.execute(automationId, mode);
    if (updated) setSettings(updated);
  }

  // O backend não devolve o modo escolhido, só até quando; por isso o prazo fica no chip.
  const currentMode: NotificationMuteMode | '' = settings?.mutedIndefinitely
    ? 'UntilReactivated'
    : settings?.muted
      ? ''
      : 'Off';

  return (
    <Card title="Notificações desta automação">
      {loading && <Loading />}
      <FormError message={error} />
      {settings && (
        <Stack $gap={12}>
          <Row $wrap>
            <Select
              aria-label="Silêncio"
              value={currentMode}
              onChange={(event) =>
                event.target.value && handleMute(event.target.value as NotificationMuteMode)
              }
              options={
                currentMode === ''
                  ? [{ value: '', label: 'Silenciada (alterar…)' }, ...MUTE_OPTIONS]
                  : MUTE_OPTIONS
              }
            />
            {settings.muted && (
              <Chip tone="warn">
                {settings.mutedIndefinitely
                  ? 'Silenciada até reativar'
                  : `Silenciada até ${formatDateTime(settings.mutedUntilUtc)}`}
              </Chip>
            )}
          </Row>
          <FormError message={mute.error} />
          <div>
            {settings.preferences.map((preference) => {
              const type = notificationTypes[preference.type];
              const priority = notificationPriorities[preference.priority];
              return (
                <ListItem key={preference.type}>
                  <Stack $gap={2}>
                    <strong>{type.label}</strong>
                    <Muted>{type.description}</Muted>
                  </Stack>
                  <Spacer />
                  <Chip tone={priority.tone}>{priority.label}</Chip>
                  {!preference.configurable && <Muted>sempre ligada</Muted>}
                  <Toggle
                    label={type.label}
                    checked={preference.enabled}
                    disabled={!preference.configurable || updatePreferences.loading}
                    onChange={(enabled) => toggle(preference.type, enabled)}
                  />
                </ListItem>
              );
            })}
          </div>
        </Stack>
      )}
    </Card>
  );
}
