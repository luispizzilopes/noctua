import { useCallback } from 'react';
import {
  emailService,
  type AutomationEmailPayload,
  type EmailAccountPayload,
  type EmailTemplatePayload,
} from '../services/email/emailService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useEmailAccounts() {
  const { data, loading, error, reload } = useFetch(() => emailService.getAccounts(), []);
  return { accounts: data?.items ?? [], loading, error, reload };
}

export function useEmailAccountMutations() {
  const create = useMutation(
    useCallback((payload: EmailAccountPayload) => emailService.createAccount(payload), []),
  );
  const update = useMutation(
    useCallback(
      (id: string, payload: EmailAccountPayload) => emailService.updateAccount(id, payload),
      [],
    ),
  );
  const remove = useMutation(useCallback((id: string) => emailService.removeAccount(id), []));
  const test = useMutation(
    useCallback((id: string, to: string) => emailService.testAccount(id, to), []),
  );
  return { create, update, remove, test };
}

export function useEmailTemplates() {
  const { data, loading, error, reload } = useFetch(() => emailService.getTemplates(), []);
  return { templates: data?.items ?? [], loading, error, reload };
}

export function useEmailTemplateMutations() {
  const create = useMutation(
    useCallback((payload: EmailTemplatePayload) => emailService.createTemplate(payload), []),
  );
  const update = useMutation(
    useCallback(
      (id: string, payload: EmailTemplatePayload) => emailService.updateTemplate(id, payload),
      [],
    ),
  );
  const remove = useMutation(useCallback((id: string) => emailService.removeTemplate(id), []));
  const preview = useMutation(
    useCallback(
      (payload: Pick<EmailTemplatePayload, 'subject' | 'body' | 'format'>) =>
        emailService.previewTemplate(payload),
      [],
    ),
  );
  return { create, update, remove, preview };
}

export function useAutomationEmail(automationId: string | undefined) {
  const { data, loading, error, setData } = useFetch(
    () => (automationId ? emailService.getAutomationEmail(automationId) : Promise.resolve(null)),
    [automationId],
  );
  return { rule: data, loading, error, setRule: setData };
}

export function useAutomationEmailMutations() {
  const save = useMutation(
    useCallback(
      (automationId: string, payload: AutomationEmailPayload) =>
        emailService.saveAutomationEmail(automationId, payload),
      [],
    ),
  );
  const remove = useMutation(
    useCallback((automationId: string) => emailService.removeAutomationEmail(automationId), []),
  );
  return { save, remove };
}
