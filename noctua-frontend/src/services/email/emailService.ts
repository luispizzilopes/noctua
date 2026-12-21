import type { PaginatedResult } from '../../types/pagination';
import { fetchAllPages } from '../../utils/pagination';
import api from '../api/api';

export type EmailSecurity = 'None' | 'StartTls' | 'SslOnConnect';
export type EmailFormat = 'PlainText' | 'Html';
export type EmailSendOn = 'Always' | 'OnSuccess' | 'OnFailure';

export interface EmailAccountResponse {
  id: string;
  name: string;
  host: string;
  port: number;
  security: EmailSecurity;
  username: string | null;
  hasPassword: boolean;
  readable: boolean;
  fromAddress: string;
  fromName: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

// A senha só vai se preenchida: ausente (null) mantém a atual e vazia ("") remove. O backend nunca a devolve (RN-P10).
export interface EmailAccountPayload {
  name: string;
  host: string;
  port: number;
  security: EmailSecurity;
  username: string | null;
  password: string | null;
  fromAddress: string;
  fromName: string | null;
}

export interface EmailTemplateResponse {
  id: string;
  name: string;
  description: string | null;
  subject: string;
  body: string;
  format: EmailFormat;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface EmailTemplatePayload {
  name: string;
  description: string | null;
  subject: string;
  body: string;
  format: EmailFormat;
}

export interface EmailPreviewResponse {
  subject: string;
  body: string;
  format: EmailFormat;
}

// Um modelo OU uma mensagem simples, nunca os dois.
export interface AutomationEmailPayload {
  enabled: boolean;
  accountId: string;
  recipients: string[];
  sendOn: EmailSendOn;
  subject: string | null;
  templateId: string | null;
  message: string | null;
}

export interface AutomationEmailResponse extends AutomationEmailPayload {
  automationId: string;
  lastSentAtUtc: string | null;
  lastError: string | null;
}

export const emailService = {
  // Todas as contas, de todas as páginas.
  getAccounts(): Promise<PaginatedResult<EmailAccountResponse>> {
    return fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<EmailAccountResponse>>(
        '/api/v1/email-accounts',
        { params: { page, pageSize } },
      );
      return data;
    });
  },

  async createAccount(payload: EmailAccountPayload): Promise<EmailAccountResponse> {
    const { data } = await api.post<EmailAccountResponse>('/api/v1/email-accounts', payload);
    return data;
  },

  async updateAccount(id: string, payload: EmailAccountPayload): Promise<EmailAccountResponse> {
    const { data } = await api.put<EmailAccountResponse>(`/api/v1/email-accounts/${id}`, payload);
    return data;
  },

  async removeAccount(id: string): Promise<void> {
    await api.delete(`/api/v1/email-accounts/${id}`);
  },

  async testAccount(id: string, to: string): Promise<void> {
    await api.post(`/api/v1/email-accounts/${id}/test`, { to });
  },

  // Todos os modelos de mensagem, de todas as páginas.
  getTemplates(): Promise<PaginatedResult<EmailTemplateResponse>> {
    return fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<EmailTemplateResponse>>(
        '/api/v1/email-templates',
        { params: { page, pageSize } },
      );
      return data;
    });
  },

  async createTemplate(payload: EmailTemplatePayload): Promise<EmailTemplateResponse> {
    const { data } = await api.post<EmailTemplateResponse>('/api/v1/email-templates', payload);
    return data;
  },

  async updateTemplate(id: string, payload: EmailTemplatePayload): Promise<EmailTemplateResponse> {
    const { data } = await api.put<EmailTemplateResponse>(`/api/v1/email-templates/${id}`, payload);
    return data;
  },

  async removeTemplate(id: string): Promise<void> {
    await api.delete(`/api/v1/email-templates/${id}`);
  },

  async previewTemplate(
    payload: Pick<EmailTemplatePayload, 'subject' | 'body' | 'format'>,
  ): Promise<EmailPreviewResponse> {
    const { data } = await api.post<EmailPreviewResponse>(
      '/api/v1/email-templates/preview',
      payload,
    );
    return data;
  },

  // 404 quando a automação ainda não tem e-mail configurado: vira null, não erro.
  async getAutomationEmail(automationId: string): Promise<AutomationEmailResponse | null> {
    const response = await api.get<AutomationEmailResponse>(
      `/api/v1/automations/${automationId}/email`,
      { validateStatus: (status) => status === 200 || status === 404 },
    );
    return response.status === 404 ? null : response.data;
  },

  async saveAutomationEmail(
    automationId: string,
    payload: AutomationEmailPayload,
  ): Promise<AutomationEmailResponse> {
    const { data } = await api.put<AutomationEmailResponse>(
      `/api/v1/automations/${automationId}/email`,
      payload,
    );
    return data;
  },

  async removeAutomationEmail(automationId: string): Promise<void> {
    await api.delete(`/api/v1/automations/${automationId}/email`);
  },
};
