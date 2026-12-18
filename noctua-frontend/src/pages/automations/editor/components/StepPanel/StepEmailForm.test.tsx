import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { NO_ACCOUNT, type StepDocument } from '../../../../../types/automation';
import { StepEmailForm } from './StepEmailForm';

vi.mock('../../../../../hooks/useEmail', () => ({
  useEmailAccounts: () => ({ accounts: [{ id: 'acc1', name: 'Principal' }], loading: false }),
  useEmailTemplates: () => ({ templates: [{ id: 't1', name: 'Resumo' }], loading: false }),
}));

const step: StepDocument = {
  key: 'avisar',
  name: 'Avisar',
  instruction: 'Olá {cliente}',
  actionType: 'Email',
  email: { accountId: 'acc1', recipients: ['ana@exemplo.com'], templateId: null, subject: null },
};

function renderForm(onChange = vi.fn(), value: StepDocument = step) {
  render(
    <MemoryRouter>
      <StepEmailForm step={value} onChange={onChange} />
    </MemoryRouter>,
  );
  return onChange;
}

describe('StepEmailForm', () => {
  it('mostra a mensagem simples da etapa e edita a instrução', async () => {
    const onChange = renderForm();

    const message = screen.getByRole('textbox', { name: /^Mensagem/ });
    expect((message as HTMLTextAreaElement).value).toBe('Olá {cliente}');

    await userEvent.type(message, '!');
    expect(onChange).toHaveBeenLastCalledWith({ instruction: 'Olá {cliente}!' });
  });

  it('em HTML mostra o campo HTML e mantém o formato ao editar', async () => {
    const onChange = renderForm(vi.fn(), {
      ...step,
      instruction: '<p>Olá</p>',
      email: { ...step.email!, format: 'Html' },
    });

    const html = screen.getByRole('textbox', { name: /^HTML/ });
    expect((html as HTMLTextAreaElement).value).toBe('<p>Olá</p>');

    await userEvent.type(html, '!');
    expect(onChange).toHaveBeenLastCalledWith({ instruction: '<p>Olá</p>!' });
  });

  it('com modelo escolhido esconde a mensagem e pede o modelo', () => {
    renderForm(vi.fn(), { ...step, instruction: '', email: { ...step.email!, templateId: 't1' } });

    expect(screen.queryByRole('textbox', { name: /^Mensagem/ })).toBeNull();
    expect(screen.getByText('Modelo')).toBeTruthy();
    expect(screen.getByRole('textbox', { name: /^Assunto \(opcional\)/ })).toBeTruthy();
  });

  it('sem e-mail configurado começa sem conta e sem destinatários', () => {
    renderForm(vi.fn(), { ...step, email: null });

    expect(screen.getByText('Escolha a conta…')).toBeTruthy();
    expect(NO_ACCOUNT).toBe('00000000-0000-0000-0000-000000000000');
  });
});
