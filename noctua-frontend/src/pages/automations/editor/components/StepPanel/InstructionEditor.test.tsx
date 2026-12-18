import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import type { ReturnField } from '../../../../../types/automation';
import type { InstructionReference } from '../../../../../utils/instructionReferences';
import { InstructionEditor } from './InstructionEditor';

const fields: ReturnField[] = [
  { name: 'total_correcoes', type: 'Number' },
  { name: 'resumo_bugs', type: 'Text', description: 'um item por bug' },
];

const references: InstructionReference[] = [
  { insert: '{cliente}', group: 'Variáveis', detail: 'padrão: Acme' },
  {
    insert: '{etapas.coleta.itens}',
    group: 'Etapas anteriores',
    detail: 'itens de COLETA (lista de textos)',
  },
];

function Harness({
  initial = '',
  onCreateField = vi.fn(),
}: {
  initial?: string;
  onCreateField?: (name: string) => void;
}) {
  const [value, setValue] = useState(initial);
  return (
    <InstructionEditor
      value={value}
      onChange={setValue}
      fields={fields}
      references={references}
      onCreateField={onCreateField}
    />
  );
}

const area = () => screen.getByRole('textbox', { name: 'Instrução' }) as HTMLTextAreaElement;
const marks = (container: HTMLElement) =>
  [...container.querySelectorAll('mark')].map((m) => m.textContent);

describe('InstructionEditor', () => {
  it('destaca campos do retorno, menções sem campo e referências, sem mudar o texto', () => {
    const text = 'Leia {cliente} e devolva @total_correcoes e @inventado.';
    const { container } = render(<Harness initial={text} />);

    expect(marks(container)).toEqual(['{cliente}', '@total_correcoes', '@inventado']);
    expect(area().value).toBe(text);
  });

  it('digitar @ sugere os campos do retorno e Enter insere o escolhido', async () => {
    render(<Harness />);

    await userEvent.type(area(), 'Devolva @res');
    expect(screen.getByRole('option', { name: /@resumo_bugs/ })).toBeTruthy();
    expect(screen.queryByRole('option', { name: /@total_correcoes/ })).toBeNull();

    await userEvent.keyboard('{Enter}');
    expect(area().value).toBe('Devolva @resumo_bugs ');
  });

  it('as setas trocam a sugestão e Esc fecha o menu', async () => {
    render(<Harness />);

    await userEvent.type(area(), '@');
    expect(screen.getAllByRole('option')).toHaveLength(2);
    await userEvent.keyboard('{ArrowDown}{Enter}');
    expect(area().value).toBe('@resumo_bugs ');

    await userEvent.type(area(), '@');
    await userEvent.keyboard('{Escape}');
    expect(screen.queryByRole('listbox')).toBeNull();
  });

  it('um nome novo oferece criar o campo e cria ao escolher', async () => {
    const onCreateField = vi.fn();
    render(<Harness onCreateField={onCreateField} />);

    await userEvent.type(area(), 'Devolva @relatorio');
    expect(screen.getByRole('option', { name: /Criar campo @relatorio/ })).toBeTruthy();
    await userEvent.keyboard('{Enter}');

    expect(onCreateField).toHaveBeenCalledWith('relatorio');
    expect(area().value).toBe('Devolva @relatorio ');
  });

  it('e-mail e pacote npm não abrem o menu de campos', async () => {
    render(<Harness />);

    await userEvent.type(area(), 'escreva para ana@exemplo.com');

    expect(screen.queryByRole('listbox')).toBeNull();
  });

  it('digitar { sugere variáveis e resultados de etapas anteriores', async () => {
    render(<Harness />);

    await userEvent.type(area(), 'Use {{etapas');
    expect(screen.getByRole('option', { name: /\{etapas\.coleta\.itens\}/ })).toBeTruthy();
    expect(screen.queryByRole('option', { name: /\{cliente\}/ })).toBeNull();

    await userEvent.keyboard('{Enter}');
    expect(area().value).toBe('Use {etapas.coleta.itens} ');
  });

  it('mostra uma sugestão para criar o campo citado e permite ignorar', async () => {
    const onCreateField = vi.fn();
    render(<Harness initial="Devolva @novo_campo" onCreateField={onCreateField} />);

    expect(screen.getByRole('status').textContent).toContain('@novo_campo');
    await userEvent.click(screen.getByRole('button', { name: /Criar campo/ }));
    expect(onCreateField).toHaveBeenCalledWith('novo_campo');

    await userEvent.click(screen.getByRole('button', { name: 'Ignorar' }));
    expect(screen.queryByRole('status')).toBeNull();
  });

  it('os chips dos campos mostram o que já foi citado e inserem a menção ao clicar', async () => {
    render(<Harness initial="Devolva @total_correcoes" />);

    const used = screen.getByTitle(/número · já citado/);
    const unused = screen.getByTitle(/um item por bug · ainda não citado/);
    expect(used).toBeTruthy();

    await userEvent.click(unused);
    expect(area().value).toBe('Devolva @total_correcoes @resumo_bugs');
  });

  it('as referências disponíveis ficam recolhidas e inserem ao clicar', async () => {
    render(<Harness initial="Para " />);

    expect(screen.queryByTitle('padrão: Acme')).toBeNull();
    await userEvent.click(screen.getByRole('button', { name: /Referências disponíveis/ }));
    await userEvent.click(screen.getByTitle('padrão: Acme'));

    expect(area().value).toBe('Para {cliente}');
  });
});
