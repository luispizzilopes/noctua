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
  separateFromOthers,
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

describe('separateFromOthers', () => {
  const card = (x: number, y: number) => ({ x, y, width: 230, height: 100 });

  it('não mexe no card que já tem o espaço livre', () => {
    expect(separateFromOthers(card(400, 0), [card(0, 0)], 40)).toEqual({ x: 400, y: 0 });
  });

  it('empurra o card solto em cima de outro para o lado mais próximo, deixando o espaço', () => {
    // Solto na metade direita do vizinho: o caminho mais curto é seguir para a direita.
    expect(separateFromOthers(card(200, 40), [card(0, 0)], 40)).toEqual({ x: 270, y: 40 });
    // Solto mais para cima do que para o lado: sobe, ficando com 40 px de vão.
    expect(separateFromOthers(card(20, -10), [card(0, 0)], 40)).toEqual({ x: 20, y: -140 });
  });

  it('também respeita o espaço quando só chega perto, sem encostar', () => {
    const result = separateFromOthers(card(250, 0), [card(0, 0)], 40);

    expect(result.x - 230).toBeGreaterThanOrEqual(40);
  });

  it('continua afastando quando o novo lugar bate em outro card', () => {
    const others = [card(0, 0), card(270, 0)];

    const result = separateFromOthers(card(10, 0), others, 40);

    for (const other of others) {
      const separated =
        result.x + 230 + 40 <= other.x ||
        result.x >= other.x + 230 + 40 ||
        result.y + 100 + 40 <= other.y ||
        result.y >= other.y + 100 + 40;
      expect(separated).toBe(true);
    }
  });
});
