import { render, screen, act } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { beforeEach, describe, expect, it } from 'vitest';
import { PrivateRoutes } from './PrivateRoutes';
import { setToken, UNAUTHORIZED_EVENT } from '../services/api/api';

function renderAt(path: string) {
  const router = createMemoryRouter(
    [
      { path: '/setup', element: <div>tela de setup</div> },
      { element: <PrivateRoutes />, children: [{ path: '/', element: <div>painel</div> }] },
    ],
    { initialEntries: [path] },
  );
  render(<RouterProvider router={router} />);
}

describe('PrivateRoutes', () => {
  beforeEach(() => localStorage.clear());

  it('sem token leva a /setup', () => {
    renderAt('/');
    expect(screen.getByText('tela de setup')).toBeTruthy();
  });

  it('com token mostra a rota privada', () => {
    setToken('nct_abc');
    renderAt('/');
    expect(screen.getByText('painel')).toBeTruthy();
  });

  it('volta a /setup quando a API recusa o token', () => {
    setToken('nct_abc');
    renderAt('/');
    act(() => {
      localStorage.removeItem('noctua:token');
      window.dispatchEvent(new CustomEvent(UNAUTHORIZED_EVENT));
    });
    expect(screen.getByText('tela de setup')).toBeTruthy();
  });
});
