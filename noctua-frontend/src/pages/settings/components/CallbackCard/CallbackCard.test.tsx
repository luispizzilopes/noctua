import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../../../components/common';
import type { CallbackSettingsResponse } from '../../../../services/settings/settingsService';
import { CallbackCard } from './CallbackCard';

const state = vi.hoisted(() => ({
  settings: null as CallbackSettingsResponse | null,
  replace: vi.fn(),
  saveError: null as string | null,
}));

vi.mock('../../../../hooks/useSettings', () => ({
  useCallbackSettings: () => ({
    settings: state.settings,
    loading: false,
    error: null,
    replace: state.replace,
    saving: false,
    saveError: state.saveError,
    resetError: vi.fn(),
  }),
}));

const response = (patch: Partial<CallbackSettingsResponse> = {}): CallbackSettingsResponse => ({
  publicBaseUrl: null,
  localBaseUrl: 'http://127.0.0.1:15000',
  maxBodyBytes: 1048576,
  maxPerTokenPerMinute: 10,
  maxPerOriginPerMinute: 60,
  defaultDeadlineMinutes: 1440,
  maxDeadlineMinutes: 43200,
  ...patch,
});

function renderCard() {
  render(
    <ToastProvider>
      <CallbackCard />
    </ToastProvider>,
  );
}

describe('CallbackCard', () => {
  beforeEach(() => {
    state.settings = response();
    state.saveError = null;
    state.replace.mockReset();
    state.replace.mockImplementation(async (payload) => ({ ...response(), ...payload }));
  });

  it('sem URL pública mostra o exemplo local e explica que serviços externos não o alcançam', () => {
    renderCard();

    expect(screen.getByLabelText('Exemplo de endereço do callback').textContent).toBe(
      'http://127.0.0.1:15000/api/v1/callbacks/<token>',
    );
    expect(screen.getByText(/serviços externos não o alcançam/)).toBeTruthy();
    expect(screen.getByText(/ngrok ou\s+cloudflared/)).toBeTruthy();
  });

  it('digitar a URL atualiza o exemplo na hora', async () => {
    renderCard();

    await userEvent.type(
      screen.getByRole('textbox', { name: /URL pública base/ }),
      'https://abc.ngrok.app',
    );

    expect(screen.getByLabelText('Exemplo de endereço do callback').textContent).toBe(
      'https://abc.ngrok.app/api/v1/callbacks/<token>',
    );
  });

  it('salvar envia a URL com os limites atuais', async () => {
    renderCard();

    await userEvent.type(
      screen.getByRole('textbox', { name: /URL pública base/ }),
      'https://abc.ngrok.app',
    );
    await userEvent.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(state.replace).toHaveBeenCalledWith({
      publicBaseUrl: 'https://abc.ngrok.app',
      maxBodyBytes: 1048576,
      maxPerTokenPerMinute: 10,
      maxPerOriginPerMinute: 60,
      defaultDeadlineMinutes: 1440,
      maxDeadlineMinutes: 43200,
    });
  });

  it('limpar o campo remove a URL pública (envia nulo)', async () => {
    state.settings = response({ publicBaseUrl: 'https://abc.ngrok.app' });
    renderCard();

    await userEvent.clear(screen.getByRole('textbox', { name: /URL pública base/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(state.replace).toHaveBeenCalledWith(expect.objectContaining({ publicBaseUrl: null }));
  });

  it('só habilita "Salvar" quando a URL mudou', async () => {
    state.settings = response({ publicBaseUrl: 'https://abc.ngrok.app' });
    renderCard();

    expect((screen.getByRole('button', { name: 'Salvar' }) as HTMLButtonElement).disabled).toBe(
      true,
    );

    await userEvent.type(screen.getByRole('textbox', { name: /URL pública base/ }), '/x');

    expect((screen.getByRole('button', { name: 'Salvar' }) as HTMLButtonElement).disabled).toBe(
      false,
    );
  });

  it('mostra o erro de formato que a API devolveu (extractApiError)', () => {
    state.saveError =
      'Só esquema, host e porta são aceitos na URL pública: sem caminho, consulta nem fragmento.';
    renderCard();

    expect(screen.getByText(/Só esquema, host e porta são aceitos/)).toBeTruthy();
  });

  it('copia o exemplo de endereço', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    renderCard();

    await userEvent.click(screen.getByRole('button', { name: 'Copiar exemplo de endereço' }));

    expect(writeText).toHaveBeenCalledWith('http://127.0.0.1:15000/api/v1/callbacks/<token>');
  });
});
