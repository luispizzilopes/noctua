import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../../../../components/common';
import type { AutomationEmailResponse } from '../../../../../services/email/emailService';
import { AutomationEmailCard } from './AutomationEmailCard';

const state = vi.hoisted(() => ({
  rule: null as AutomationEmailResponse | null,
  accounts: [] as { id: string; name: string }[],
  templates: [] as { id: string; name: string }[],
  save: vi.fn(),
  remove: vi.fn(),
}));

vi.mock('../../../../../hooks/useEmail', () => {
  const mutation = (execute: () => unknown) => ({
    execute,
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  });
  return {
    useAutomationEmail: () => ({ rule: state.rule, loading: false, error: null, setRule: vi.fn() }),
    useEmailAccounts: () => ({
      accounts: state.accounts,
      loading: false,
      error: null,
      reload: vi.fn(),
    }),
    useEmailTemplates: () => ({
      templates: state.templates,
      loading: false,
      error: null,
      reload: vi.fn(),
    }),
    useAutomationEmailMutations: () => ({
      save: mutation(state.save),
      remove: mutation(state.remove),
    }),
  };
});

const baseRule: AutomationEmailResponse = {
  automationId: 'a1',
  enabled: true,
  accountId: 'acc1',
  recipients: ['ana@exemplo.com'],
  sendOn: 'OnFailure',
  subject: null,
  templateId: null,
  message: 'Terminou: {execucao.estado}',
  lastSentAtUtc: null,
  lastError: null,
};

function renderCard() {
  render(
    <MemoryRouter>
      <ToastProvider>
        <AutomationEmailCard automationId="a1" />
      </ToastProvider>
    </MemoryRouter>,
  );
}

describe('AutomationEmailCard', () => {
  beforeEach(() => {
    state.rule = null;
    state.accounts = [{ id: 'acc1', name: 'Principal' }];
    state.templates = [{ id: 't1', name: 'Resumo' }];
    state.save.mockReset().mockResolvedValue({ ...baseRule });
    state.remove.mockReset().mockResolvedValue({});
  });

  it('sem contas cadastradas manda cadastrar uma em vez de mostrar o formulário', () => {
    state.accounts = [];
    renderCard();

    expect(screen.getByRole('link', { name: 'E-mail' }).getAttribute('href')).toBe('/email');
    expect(screen.queryByRole('button', { name: 'Salvar e-mail' })).toBeNull();
  });

  it('não deixa salvar sem conta, destinatário e conteúdo', () => {
    renderCard();

    const save = screen.getByRole('button', { name: 'Salvar e-mail' }) as HTMLButtonElement;
    expect(save.disabled).toBe(true);
  });

  it('salva uma mensagem simples sem modelo', async () => {
    state.rule = baseRule;
    renderCard();

    await userEvent.click(screen.getByRole('button', { name: 'Salvar e-mail' }));

    await waitFor(() => expect(state.save).toHaveBeenCalledTimes(1));
    expect(state.save).toHaveBeenCalledWith('a1', {
      enabled: true,
      accountId: 'acc1',
      recipients: ['ana@exemplo.com'],
      sendOn: 'OnFailure',
      subject: null,
      templateId: null,
      message: 'Terminou: {execucao.estado}',
    });
  });

  it('salva com o modelo escolhido e sem mensagem', async () => {
    state.rule = { ...baseRule, templateId: 't1', message: null, subject: 'Assunto próprio' };
    renderCard();

    await userEvent.click(screen.getByRole('button', { name: 'Salvar e-mail' }));

    await waitFor(() => expect(state.save).toHaveBeenCalledTimes(1));
    expect(state.save).toHaveBeenCalledWith(
      'a1',
      expect.objectContaining({ templateId: 't1', message: null, subject: 'Assunto próprio' }),
    );
  });

  it('mostra o último erro de envio e permite remover a configuração', async () => {
    state.rule = { ...baseRule, lastError: 'o servidor recusou o usuário ou a senha.' };
    renderCard();

    expect(screen.getByText('Último envio falhou')).toBeTruthy();
    expect(screen.getByText('o servidor recusou o usuário ou a senha.')).toBeTruthy();

    await userEvent.click(screen.getByRole('button', { name: 'Remover' }));

    await waitFor(() => expect(state.remove).toHaveBeenCalledWith('a1'));
  });
});
