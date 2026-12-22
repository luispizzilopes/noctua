import { useState } from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { TagPicker, type TagOption } from './TagPicker';

const SUGGESTIONS: TagOption[] = [
  { name: 'Kerdos', color: '#3A7BD5', automationCount: 3 },
  { name: 'finanças', color: null, automationCount: 1 },
];

function Harness({ initial = [] as string[] }) {
  const [tags, setTags] = useState(initial);
  return (
    <>
      <TagPicker label="Etiquetas" tags={tags} suggestions={SUGGESTIONS} onChange={setTags} />
      <output data-testid="value">{tags.join('|')}</output>
    </>
  );
}

const value = () => screen.getByTestId('value').textContent;

describe('TagPicker', () => {
  it('sugere as etiquetas existentes ao digitar', async () => {
    render(<Harness />);
    await userEvent.type(screen.getByRole('combobox', { name: 'Etiquetas' }), 'ker');

    const options = screen.getAllByRole('option');
    expect(options).toHaveLength(1);
    expect(options[0].textContent).toContain('Kerdos');
  });

  it('grafia equivalente reaproveita a etiqueta existente', async () => {
    render(<Harness />);
    await userEvent.type(screen.getByRole('combobox', { name: 'Etiquetas' }), '  kerdos {Enter}');

    expect(value()).toBe('Kerdos');
  });

  it('escolher uma sugestão com o mouse a adiciona', async () => {
    render(<Harness />);
    await userEvent.click(screen.getByRole('combobox', { name: 'Etiquetas' }));
    await userEvent.click(screen.getByRole('option', { name: /finanças/ }));

    expect(value()).toBe('finanças');
  });

  it('não repete uma etiqueta equivalente nem sugere a que já está escolhida', async () => {
    render(<Harness initial={['Kerdos']} />);
    const input = screen.getByRole('combobox', { name: 'Etiquetas' });
    await userEvent.type(input, 'KERDOS{Enter}');

    expect(value()).toBe('Kerdos');
    await userEvent.type(input, 'k');
    expect(screen.queryByRole('option', { name: /Kerdos/ })).toBeNull();
  });

  it('cria uma etiqueta nova quando nada é equivalente e remove pelo botão', async () => {
    render(<Harness />);
    await userEvent.type(screen.getByRole('combobox', { name: 'Etiquetas' }), 'nova,');
    expect(value()).toBe('nova');

    await userEvent.click(screen.getByRole('button', { name: 'Remover nova' }));
    expect(value()).toBe('');
  });
});
