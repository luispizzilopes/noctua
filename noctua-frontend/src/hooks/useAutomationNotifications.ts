import { useCallback } from 'react';
import {
  automationNotificationService,
  type NotificationMuteMode,
  type NotificationType,
} from '../services/automation/automationNotificationService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useAutomationNotificationSettings(automationId: string | undefined) {
  const { data, loading, error, setData } = useFetch(
    () => (automationId ? automationNotificationService.get(automationId) : Promise.resolve(null)),
    [automationId],
  );
  return { settings: data, loading, error, setSettings: setData };
}

export function useAutomationNotificationMutations() {
  const updatePreferences = useMutation(
    useCallback(
      (id: string, preferences: Partial<Record<NotificationType, boolean>>) =>
        automationNotificationService.updatePreferences(id, preferences),
      [],
    ),
  );
  const mute = useMutation(
    useCallback(
      (id: string, mode: NotificationMuteMode) => automationNotificationService.mute(id, mode),
      [],
    ),
  );
  return { updatePreferences, mute };
}
