import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { Modal } from '../Modal/Modal';
import { Select } from './Select';

const OPTIONS = [
  { value: 'a', label: 'Alta' },
  { value: 'n', label: 'Normal' },
  { value: 'b', label: 'Baixa' },
];

function Harness({ onPick }: { onPick?: (value: string) => void }) {
  const [value, setValue] = useState('n');
  return (
    <Select
      label="Prioridade"
      value={value}
      options={OPTIONS}
      onChange={(event) => {
        setValue(event.target.value);
        onPick?.(event.target.value);
      }}
    />
  );
}

describe('Select', () => {
  it('mostra a opção atual e abre a lista ao clicar', async () => {
    render(<Harness />);
    const trigger = screen.getByRole('combobox', { name: 'Prioridade' });
    expect(trigger.textContent).toBe('Normal');

    await userEvent.click(trigger);

    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Alta',
      'Normal',
      'Baixa',
    ]);
    expect(screen.getByRole('option', { name: 'Normal' }).getAttribute('aria-selected')).toBe(
      'true',
    );
  });

  it('escolhe pelo clique e fecha', async () => {
    const onPick = vi.fn();
    render(<Harness onPick={onPick} />);
    await userEvent.click(screen.getByRole('combobox'));
    await userEvent.click(screen.getByRole('option', { name: 'Baixa' }));

    expect(onPick).toHaveBeenCalledWith('b');
    expect(screen.queryByRole('listbox')).toBeNull();
    expect(screen.getByRole('combobox').textContent).toBe('Baixa');
  });

  it('navega e escolhe pelo teclado', async () => {
    const onPick = vi.fn();
    render(<Harness onPick={onPick} />);
    screen.getByRole('combobox').focus();

    await userEvent.keyboard('{ArrowDown}'); // abre, ativa "Normal"
    await userEvent.keyboard('{ArrowDown}{Enter}');

    expect(onPick).toHaveBeenCalledWith('b');
  });

  it('salta para a opção que começa com a letra digitada', async () => {
    const onPick = vi.fn();
    render(<Harness onPick={onPick} />);
    screen.getByRole('combobox').focus();
    await userEvent.keyboard('{Enter}');
    await userEvent.keyboard('a{Enter}');

    expect(onPick).toHaveBeenCalledWith('a');
  });

  it('Escape fecha só o dropdown, não o modal em volta', async () => {
    const onClose = vi.fn();
    render(
      <Modal title="Teste" onClose={onClose}>
        <Harness />
      </Modal>,
    );
    screen.getByRole('combobox').focus();
    await userEvent.keyboard('{Enter}');
    expect(screen.getByRole('listbox')).toBeTruthy();

    await userEvent.keyboard('{Escape}');
    expect(screen.queryByRole('listbox')).toBeNull();
    expect(onClose).not.toHaveBeenCalled();

    await userEvent.keyboard('{Escape}');
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it('fecha ao clicar fora e não abre quando desabilitado', async () => {
    render(
      <div>
        <Harness />
        <button type="button">fora</button>
        <Select value="" options={OPTIONS} onChange={() => {}} disabled aria-label="Bloqueado" />
      </div>,
    );
    await userEvent.click(screen.getByRole('combobox', { name: 'Prioridade' }));
    expect(screen.getByRole('listbox')).toBeTruthy();
    await userEvent.click(screen.getByText('fora'));
    expect(screen.queryByRole('listbox')).toBeNull();

    await userEvent.click(screen.getByRole('combobox', { name: 'Bloqueado' }));
    expect(screen.queryByRole('listbox')).toBeNull();
  });
});
