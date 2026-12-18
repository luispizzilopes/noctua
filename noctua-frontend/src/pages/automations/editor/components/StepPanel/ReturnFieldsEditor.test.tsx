import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { StepDocument } from '../../../../../types/automation';
import { ReturnFieldsEditor } from './ReturnFieldsEditor';

const base: StepDocument = {
  key: 'pesquisa',
  name: 'Pesquisa',
  instruction: 'Pesquise.',
  actionType: 'WebResearch',
  returnFields: null,
};

function renderEditor(step: Partial<StepDocument> = {}) {
  const onChange = vi.fn();
  render(<ReturnFieldsEditor step={{ ...base, ...step }} onChange={onChange} />);
  return onChange;
}

describe('ReturnFieldsEditor', () => {
  it('sem campos próprios mostra os do tipo como @campo, marcando os já citados', () => {
    renderEditor({ instruction: 'Liste em @itens.' });

    expect(screen.getByText('@itens')).toBeTruthy();
    expect(screen.getByText('@fontes')).toBeTruthy();
    expect(screen.getByText(/Retorno esperado do tipo "Pesquisa na web"/)).toBeTruthy();
  });

  it('"Personalizar campos" parte dos campos do tipo, sem perdê-los', async () => {
    const onChange = renderEditor();

    await userEvent.click(screen.getByRole('button', { name: 'Personalizar campos' }));

    expect(onChange).toHaveBeenCalledWith({
      returnFields: [
        { name: 'itens', type: 'TextList' },
        { name: 'fontes', type: 'TextList' },
      ],
    });
  });

  it('sugere criar o campo que a instrução cita e ainda não existe, com o tipo provável', async () => {
    const onChange = renderEditor({
      instruction: 'Conte tudo e devolva @total_encontrado',
      actionType: 'Free',
    });

    expect(screen.getByRole('status').textContent).toContain('@total_encontrado');
    await userEvent.click(screen.getByRole('button', { name: /Criar campo/ }));

    expect(onChange).toHaveBeenCalledWith({
      returnFields: [{ name: 'total_encontrado', type: 'Number', description: null }],
    });
  });

  it('em campo próprio, mostra se foi citado e permite citar na instrução', async () => {
    const onChange = renderEditor({
      actionType: 'Free',
      instruction: 'Devolva @a',
      returnFields: [
        { name: 'a', type: 'Text' },
        { name: 'b', type: 'Text' },
      ],
    });

    expect(screen.getByText('citado na instrução')).toBeTruthy();
    expect(screen.getByText('não citado na instrução')).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: /Citar/ }));

    expect(onChange).toHaveBeenCalledWith({ instruction: 'Devolva @a @b' });
  });

  it('avisa nome inválido e repetido', () => {
    renderEditor({
      actionType: 'Free',
      returnFields: [
        { name: 'Relatorio', type: 'Text' },
        { name: 'x', type: 'Text' },
        { name: 'x', type: 'Text' },
      ],
    });

    expect(screen.getByText('Letra minúscula inicial; só minúsculas, números e _.')).toBeTruthy();
    expect(screen.getAllByText('Já existe um campo com esse nome.')).toHaveLength(2);
  });

  it('mostra o bloco que o Claude devolve com os campos da etapa', () => {
    renderEditor({
      actionType: 'Free',
      returnFields: [{ name: 'total_correcoes', type: 'Number' }],
    });

    expect(screen.getByText(/"total_correcoes": 0/)).toBeTruthy();
  });
});
