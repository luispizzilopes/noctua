import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../../../components/common';
import { HttpHostsCard } from './HttpHostsCard';

const state = vi.hoisted(() => ({
  hosts: [] as string[],
  replace: vi.fn(),
  saveError: null as string | null,
}));

vi.mock('../../../../hooks/useSettings', () => ({
  useHttpHosts: () => ({
    hosts: state.hosts,
    loading: false,
    error: null,
    replace: state.replace,
    saving: false,
    saveError: state.saveError,
    resetError: vi.fn(),
  }),
}));

function renderCard() {
  render(
    <ToastProvider>
      <HttpHostsCard />
    </ToastProvider>,
  );
}

describe('HttpHostsCard', () => {
  beforeEach(() => {
    state.hosts = [];
    state.saveError = null;
    state.replace.mockReset();
    state.replace.mockImplementation(async (hosts: string[]) => ({ hosts }));
  });

  it('sem hosts liberados explica que só destinos públicos são alcançados', () => {
    renderCard();

    expect(screen.getByText('Nenhum host liberado')).toBeTruthy();
  });

  it('adiciona um host: envia a lista inteira com o novo e limpa o campo', async () => {
    state.hosts = ['interno.local'];
    renderCard();

    await userEvent.type(screen.getByRole('textbox', { name: /Host permitido/ }), 'localhost:3000');
    await userEvent.click(screen.getByRole('button', { name: 'Adicionar host' }));

    expect(state.replace).toHaveBeenCalledWith(['interno.local', 'localhost:3000']);
    expect(
      (screen.getByRole('textbox', { name: /Host permitido/ }) as HTMLInputElement).value,
    ).toBe('');
  });

  it('Enter também adiciona', async () => {
    renderCard();

    await userEvent.type(
      screen.getByRole('textbox', { name: /Host permitido/ }),
      'api.interna{Enter}',
    );

    expect(state.replace).toHaveBeenCalledWith(['api.interna']);
  });

  it('remove um host mantendo os outros', async () => {
    state.hosts = ['localhost:3000', 'interno.local'];
    renderCard();

    await userEvent.click(screen.getByRole('button', { name: 'Remover localhost:3000' }));

    expect(state.replace).toHaveBeenCalledWith(['interno.local']);
  });

  it('mantém o texto digitado e mostra o erro quando a API recusa a entrada', async () => {
    state.replace.mockResolvedValue(null);
    state.saveError =
      'Informe só o host e, se quiser, a porta (ex.: localhost:3000), sem esquema nem caminho.';
    renderCard();

    await userEvent.type(screen.getByRole('textbox', { name: /Host permitido/ }), 'http://x/y');
    await userEvent.click(screen.getByRole('button', { name: 'Adicionar host' }));

    expect(
      (screen.getByRole('textbox', { name: /Host permitido/ }) as HTMLInputElement).value,
    ).toBe('http://x/y');
    expect(screen.getByText(/sem esquema nem caminho/)).toBeTruthy();
  });
});
