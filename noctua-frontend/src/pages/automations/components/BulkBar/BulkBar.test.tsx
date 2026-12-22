import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { BulkBar } from './BulkBar';
import { BulkConfirmDialog } from './BulkConfirmDialog';

function renderBar() {
  const onRequest = vi.fn();
  const onClear = vi.fn();
  render(
    <BulkBar
      title="3 selecionadas"
      folders={[{ id: 'f1', label: 'Projetos / Kerdos' }]}
      tagNames={['Kerdos']}
      busy={false}
      onClear={onClear}
      onRequest={onRequest}
    />,
  );
  return { onRequest, onClear };
}

describe('BulkBar', () => {
  it('pede ativar e pausar', async () => {
    const { onRequest } = renderBar();
    await userEvent.click(screen.getByRole('button', { name: /Ativar/ }));
    await userEvent.click(screen.getByRole('button', { name: /Pausar/ }));

    expect(onRequest).toHaveBeenNthCalledWith(1, { kind: 'Activate' });
    expect(onRequest).toHaveBeenNthCalledWith(2, { kind: 'Pause' });
  });

  it('só habilita mover depois de escolher o destino e manda a pasta escolhida', async () => {
    const { onRequest } = renderBar();
    const move = screen.getByRole('button', { name: /Mover$/ });
    expect((move as HTMLButtonElement).disabled).toBe(true);

    await userEvent.click(screen.getByRole('combobox', { name: 'Mover para a pasta' }));
    await userEvent.click(screen.getByRole('option', { name: 'Projetos / Kerdos' }));
    await userEvent.click(move);

    expect(onRequest).toHaveBeenCalledWith({ kind: 'Move', folderId: 'f1' });
  });

  it('mover para "Sem pasta" manda a raiz', async () => {
    const { onRequest } = renderBar();
    await userEvent.click(screen.getByRole('combobox', { name: 'Mover para a pasta' }));
    await userEvent.click(screen.getByRole('option', { name: 'Sem pasta (raiz)' }));
    await userEvent.click(screen.getByRole('button', { name: /Mover$/ }));

    expect(onRequest).toHaveBeenCalledWith({ kind: 'Move', folderId: null });
  });

  it('etiquetar exige o nome e tira os espaços das pontas', async () => {
    const { onRequest } = renderBar();
    const add = screen.getByRole('button', { name: /Adicionar/ });
    expect((add as HTMLButtonElement).disabled).toBe(true);

    await userEvent.type(screen.getByRole('combobox', { name: 'Etiqueta' }), '  kerdos ');
    await userEvent.click(add);
    await userEvent.click(screen.getByRole('button', { name: /Remover/ }));

    expect(onRequest).toHaveBeenNthCalledWith(1, { kind: 'AddTag', tag: 'kerdos' });
    expect(onRequest).toHaveBeenNthCalledWith(2, { kind: 'RemoveTag', tag: 'kerdos' });
  });

  it('limpa a seleção', async () => {
    const { onClear } = renderBar();
    await userEvent.click(screen.getByRole('button', { name: 'Limpar seleção' }));
    expect(onClear).toHaveBeenCalled();
  });
});

describe('BulkConfirmDialog', () => {
  const props = {
    count: 5,
    scope: '5 automações selecionadas',
    destinationName: null,
    loading: false,
    error: null,
    onConfirm: vi.fn(),
    onCancel: vi.fn(),
  };

  it('mostra a contagem e avisa que pausar não interrompe execuções', () => {
    render(<BulkConfirmDialog {...props} action={{ kind: 'Pause' }} />);
    expect(screen.getByRole('dialog', { name: 'Pausar 5 automações?' })).toBeTruthy();
    expect(screen.getByText(/terminam normalmente/)).toBeTruthy();
  });

  it('avisa que a ativação valida cada automação e que nada é excluído', () => {
    render(<BulkConfirmDialog {...props} count={1} action={{ kind: 'Activate' }} />);
    expect(screen.getByRole('dialog', { name: 'Ativar 1 automação?' })).toBeTruthy();
    expect(screen.getByText(/validação de ativação/)).toBeTruthy();
    expect(screen.getByText('Nenhuma automação é excluída.')).toBeTruthy();
  });

  it('mostra o destino ao mover', () => {
    render(
      <BulkConfirmDialog
        {...props}
        destinationName="Projetos / Kerdos"
        action={{ kind: 'Move', folderId: 'f1' }}
      />,
    );
    expect(screen.getByText(/Projetos \/ Kerdos/)).toBeTruthy();
  });
});
