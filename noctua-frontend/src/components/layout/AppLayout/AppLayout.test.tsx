import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { ThemeProvider } from '../../../contexts/ThemeContext';
import { navItems } from '../../../data/navItems';
import { AppLayout } from './AppLayout';

function renderAt(path: string) {
  const router = createMemoryRouter(
    [
      {
        element: <AppLayout />,
        children: navItems.map((item) => ({ path: item.path, element: <div>conteúdo</div> })),
      },
    ],
    { initialEntries: [path] },
  );
  render(
    <ThemeProvider>
      <RouterProvider router={router} />
    </ThemeProvider>,
  );
}

describe('AppLayout', () => {
  it('mostra todos os itens do menu e o título da seção atual', () => {
    renderAt('/runs');
    for (const item of navItems)
      expect(screen.getByRole('link', { name: item.label })).toBeTruthy();
    expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Execuções');
  });

  it('destaca a seção atual e navega pelo menu', async () => {
    renderAt('/');
    await userEvent.click(screen.getByRole('link', { name: 'Configurações' }));
    expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Configurações');
    expect(screen.getByRole('link', { name: 'Configurações' }).className).toMatch(/active/);
  });

  it('alterna o tema e lembra a escolha', async () => {
    localStorage.clear();
    renderAt('/');
    await userEvent.click(screen.getByRole('button', { name: 'Usar tema claro' }));
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(localStorage.getItem('noctua:theme')).toBe('light');
  });
});
