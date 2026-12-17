import { describe, expect, it } from 'vitest';
import type { StepDocument } from '../types/automation';
import {
  addStep,
  autoLayout,
  connect,
  describeCondition,
  moveLink,
  removeStep,
  renameStepKey,
  startSteps,
  unreachableSteps,
} from './flowGraph';

const step = (key: string, to: string[] = []): StepDocument => ({
  key,
  name: key,
  instruction: 'x',
  actionType: 'Free',
  links: to.map((target) => ({ to: target })),
});

describe('flowGraph', () => {
  it('cria etapas com chaves únicas', () => {
    const first = addStep([]);
    const second = addStep(first.steps);
    expect(first.key).toBe('etapa_1');
    expect(second.key).toBe('etapa_2');
  });

  it('liga etapas e recusa laços, duplicatas e ligação a si mesma', () => {
    const steps = [step('a', ['b']), step('b'), step('c')];
    expect(connect(steps, 'a', 'a')).toMatchObject({ ok: false });
    expect(connect(steps, 'a', 'b')).toMatchObject({
      ok: false,
      reason: expect.stringMatching(/já estão/),
    });
    expect(connect(steps, 'b', 'a')).toMatchObject({
      ok: false,
      reason: expect.stringMatching(/laço/),
    });
    const ok = connect(steps, 'b', 'c');
    expect(ok.ok).toBe(true);
    if (ok.ok) expect(ok.steps.find((s) => s.key === 'b')?.links).toEqual([{ to: 'c' }]);
  });

  it('remover uma etapa remove as ligações que chegam a ela', () => {
    const next = removeStep([step('a', ['b', 'c']), step('b'), step('c')], 'b');
    expect(next.map((s) => s.key)).toEqual(['a', 'c']);
    expect(next[0].links).toEqual([{ to: 'c' }]);
  });

  it('renomear a chave atualiza ligações e repetições', () => {
    const steps: StepDocument[] = [
      step('a', ['b']),
      { ...step('b'), repeat: { sourceStepKey: 'a', field: 'itens' } },
    ];
    const next = renameStepKey(steps, 'a', 'origem');
    expect(next[0].key).toBe('origem');
    expect(next[1].repeat?.sourceStepKey).toBe('origem');
    expect(renameStepKey(steps, 'b', 'destino')[0].links).toEqual([{ to: 'destino' }]);
  });

  it('identifica a etapa inicial e as inalcançáveis', () => {
    expect(startSteps([step('a', ['b']), step('b')])).toEqual(['a']);
    expect(startSteps([step('a'), step('b')])).toEqual(['a', 'b']);
    // duas iniciais: o backend recusa; aqui nada é marcado como inalcançável
    expect(unreachableSteps([step('a'), step('b')])).toEqual([]);
    // uma só inicial, mas um grupo que só se alcança entre si
    expect(
      unreachableSteps([step('a', ['b']), step('b'), step('c', ['d']), step('d', ['c'])]),
    ).toEqual(['c', 'd']);
  });

  it('reordena as saídas (a ordem define a avaliação das condições)', () => {
    const next = moveLink([step('a', ['b', 'c']), step('b'), step('c')], 'a', 'c', -1);
    expect(next[0].links?.map((l) => l.to)).toEqual(['c', 'b']);
    expect(moveLink(next, 'a', 'c', -1)[0].links?.map((l) => l.to)).toEqual(['c', 'b']);
  });

  it('descreve condições em português', () => {
    expect(describeCondition({ kind: 'Status', status: 'Failure' })).toBe('se falhar');
    expect(
      describeCondition({
        kind: 'Field',
        field: 'relevancia',
        operator: 'GreaterThanOrEqual',
        value: '7',
      }),
    ).toBe('relevancia ≥ 7');
    expect(describeCondition({ kind: 'Otherwise' })).toBe('caso contrário');
    expect(describeCondition(null)).toBe('');
  });

  it('distribui em colunas pela profundidade', () => {
    const layout = autoLayout([
      step('a', ['b', 'c']),
      step('b', ['d']),
      step('c', ['d']),
      step('d'),
    ]);
    expect(layout.a.x).toBeLessThan(layout.b.x);
    expect(layout.b.x).toBe(layout.c.x);
    expect(layout.b.y).not.toBe(layout.c.y);
    expect(layout.d.x).toBeGreaterThan(layout.b.x);
  });
});
