import { describe, expect, it } from 'vitest';
import type { StepDocument } from '../types/automation';
import { buildReferences } from './instructionReferences';

const step = (key: string, to: string[] = [], extra: Partial<StepDocument> = {}): StepDocument => ({
  key,
  name: key.toUpperCase(),
  instruction: '',
  actionType: 'Free',
  links: to.map((t) => ({ to: t })),
  ...extra,
});

describe('buildReferences', () => {
  const steps = [
    step('coleta', ['analise'], { actionType: 'WebResearch' }),
    step('analise', ['envio'], { returnFields: [{ name: 'total', type: 'Number' }] }),
    step('envio'),
    step('solta'),
  ];

  it('inclui variáveis, data e hora e só as etapas que vêm antes', () => {
    const inserts = buildReferences(steps[2], steps, [
      { name: 'cliente', defaultValue: 'Acme' },
    ]).map((r) => r.insert);

    expect(inserts).toContain('{cliente}');
    expect(inserts).toContain('{execucao.data}');
    expect(inserts).toContain('{etapas.coleta.itens}'); // campo do padrão do tipo
    expect(inserts).toContain('{etapas.analise.total}');
    expect(inserts).toContain('{etapas.analise.resumo}');
    expect(inserts.some((i) => i.includes('etapas.solta'))).toBe(false);
    expect(inserts.some((i) => i.includes('etapas.envio'))).toBe(false);
  });

  it('a primeira etapa não tem resultados anteriores', () => {
    expect(buildReferences(steps[0], steps, []).some((r) => r.group === 'Etapas anteriores')).toBe(
      false,
    );
  });

  it('{item} só existe em etapa com repetição', () => {
    const repeating = step('envio', [], { repeat: { sourceStepKey: 'coleta', field: 'itens' } });

    expect(buildReferences(steps[2], steps, []).some((r) => r.insert === '{item}')).toBe(false);
    expect(buildReferences(repeating, steps, []).some((r) => r.insert === '{item}')).toBe(true);
  });
});
