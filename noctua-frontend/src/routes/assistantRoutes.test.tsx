import { render, screen } from '@testing-library/react';
import { MemoryRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { navItems } from '../data/navItems';
import { EditWithAssistantRedirect } from './router';

function Where() {
  const location = useLocation();
  return <div>{`${location.pathname}${location.search}`}</div>;
}

function renderAt(entry: string) {
  render(
    <MemoryRouter initialEntries={[entry]}>
      <Routes>
        <Route path="/automations/assistant" element={<Navigate to="/assistant" replace />} />
        <Route path="/automations/:id/assistant" element={<EditWithAssistantRedirect />} />
        <Route path="*" element={<Where />} />
      </Routes>
    </MemoryRouter>,
  );
}

describe('rotas do assistente', () => {
  it('o Assistente está na sidebar', () => {
    expect(navItems.find((item) => item.path === '/assistant')?.label).toBe('Assistente');
  });

  it('o endereço antigo de criar leva ao Assistente', () => {
    renderAt('/automations/assistant');
    expect(screen.getByText('/assistant')).toBeTruthy();
  });

  it('o endereço antigo de editar leva ao Assistente já com a automação como alvo', () => {
    renderAt('/automations/a1/assistant');
    expect(screen.getByText('/assistant?automation=a1')).toBeTruthy();
  });
});
