import type { Condition, LinkDocument, StepDocument } from '../types/automation';

// Operações puras sobre as etapas e ligações do documento. A validação final (uma só etapa inicial,
// tudo alcançável, sem laços: RN-S14 a RN-S19) é sempre do backend; aqui só se evita o que já se sabe inválido.

export interface Position {
  x: number;
  y: number;
}

export const KEY_PATTERN = /^[a-z][a-z0-9_]*$/;

export function uniqueKey(steps: StepDocument[], base = 'etapa'): string {
  const taken = new Set(steps.map((step) => step.key));
  let index = steps.length + 1;
  while (taken.has(`${base}_${index}`)) index++;
  return `${base}_${index}`;
}

export function addStep(steps: StepDocument[]): { steps: StepDocument[]; key: string } {
  const key = uniqueKey(steps);
  const step: StepDocument = {
    key,
    name: `Etapa ${steps.length + 1}`,
    instruction: '',
    actionType: 'Free',
    links: [],
  };
  return { steps: [...steps, step], key };
}

export function removeStep(steps: StepDocument[], key: string): StepDocument[] {
  return steps
    .filter((step) => step.key !== key)
    .map((step) => ({
      ...step,
      links: (step.links ?? []).filter((link) => link.to !== key),
      repeat:
        step.repeat && (step.repeat.sourceStepKey === key || step.repeat.endStepKey === key)
          ? null
          : step.repeat,
    }));
}

export function updateStep(
  steps: StepDocument[],
  key: string,
  patch: Partial<StepDocument>,
): StepDocument[] {
  return steps.map((step) => (step.key === key ? { ...step, ...patch } : step));
}

// Renomear a chave técnica mantém a identidade (`id`) e atualiza quem a referencia.
export function renameStepKey(
  steps: StepDocument[],
  oldKey: string,
  newKey: string,
): StepDocument[] {
  return steps.map((step) => ({
    ...step,
    key: step.key === oldKey ? newKey : step.key,
    links: (step.links ?? []).map((link) => (link.to === oldKey ? { ...link, to: newKey } : link)),
    repeat: step.repeat
      ? {
          ...step.repeat,
          sourceStepKey: step.repeat.sourceStepKey === oldKey ? newKey : step.repeat.sourceStepKey,
          endStepKey: step.repeat.endStepKey === oldKey ? newKey : step.repeat.endStepKey,
        }
      : step.repeat,
  }));
}

// Há caminho de `from` até `to` seguindo as ligações?
export function hasPath(steps: StepDocument[], from: string, to: string): boolean {
  const next = new Map(steps.map((step) => [step.key, (step.links ?? []).map((link) => link.to)]));
  const seen = new Set<string>();
  const stack = [from];
  while (stack.length > 0) {
    const current = stack.pop() as string;
    if (current === to) return true;
    if (seen.has(current)) continue;
    seen.add(current);
    stack.push(...(next.get(current) ?? []));
  }
  return false;
}

export type ConnectResult = { ok: true; steps: StepDocument[] } | { ok: false; reason: string };

export function connect(steps: StepDocument[], from: string, to: string): ConnectResult {
  if (from === to) return { ok: false, reason: 'Uma etapa não pode ligar a ela mesma.' };
  const source = steps.find((step) => step.key === from);
  if (!source || !steps.some((step) => step.key === to))
    return { ok: false, reason: 'Etapa não encontrada.' };
  if ((source.links ?? []).some((link) => link.to === to))
    return { ok: false, reason: 'Essas etapas já estão ligadas.' };
  if (hasPath(steps, to, from))
    return {
      ok: false,
      reason: 'Essa ligação formaria um laço; laços não são permitidos (RN-S16).',
    };
  return { ok: true, steps: updateStep(steps, from, { links: [...(source.links ?? []), { to }] }) };
}

export function updateLink(
  steps: StepDocument[],
  from: string,
  to: string,
  patch: Partial<LinkDocument>,
): StepDocument[] {
  return steps.map((step) =>
    step.key === from
      ? {
          ...step,
          links: (step.links ?? []).map((link) => (link.to === to ? { ...link, ...patch } : link)),
        }
      : step,
  );
}

export function removeLink(steps: StepDocument[], from: string, to: string): StepDocument[] {
  return steps.map((step) =>
    step.key === from
      ? { ...step, links: (step.links ?? []).filter((link) => link.to !== to) }
      : step,
  );
}

// As condições são avaliadas na ordem das saídas (RN-S15).
export function moveLink(
  steps: StepDocument[],
  from: string,
  to: string,
  direction: -1 | 1,
): StepDocument[] {
  return steps.map((step) => {
    if (step.key !== from) return step;
    const links = [...(step.links ?? [])];
    const index = links.findIndex((link) => link.to === to);
    const target = index + direction;
    if (index < 0 || target < 0 || target >= links.length) return step;
    [links[index], links[target]] = [links[target], links[index]];
    return { ...step, links };
  });
}

// Etapas sem ligação de entrada: o backend exige exatamente uma (a etapa inicial).
export function startSteps(steps: StepDocument[]): string[] {
  const targets = new Set(steps.flatMap((step) => (step.links ?? []).map((link) => link.to)));
  return steps.filter((step) => !targets.has(step.key)).map((step) => step.key);
}

// Etapas que não podem ser alcançadas a partir da inicial (apenas quando há uma só inicial).
export function unreachableSteps(steps: StepDocument[]): string[] {
  const starts = startSteps(steps);
  if (starts.length !== 1) return [];
  return steps.filter((step) => !hasPath(steps, starts[0], step.key)).map((step) => step.key);
}

export function describeCondition(condition: Condition | null | undefined): string {
  if (!condition) return '';
  switch (condition.kind) {
    case 'Status':
      return {
        Success: 'se sucesso',
        Failure: 'se falhar',
        NothingFound: 'se nada encontrado',
        undefined: '',
      }[String(condition.status) as 'Success' | 'Failure' | 'NothingFound' | 'undefined'];
    case 'Field': {
      const symbols: Record<string, string> = {
        Equals: '=',
        NotEquals: '≠',
        GreaterThan: '>',
        GreaterThanOrEqual: '≥',
        LessThan: '<',
        LessThanOrEqual: '≤',
        Contains: 'contém',
        IsEmpty: 'vazio',
        IsNotEmpty: 'não vazio',
      };
      const operator = symbols[condition.operator ?? ''] ?? '';
      const value =
        condition.operator === 'IsEmpty' || condition.operator === 'IsNotEmpty'
          ? ''
          : ` ${condition.value ?? ''}`;
      return `${condition.field ?? '?'} ${operator}${value}`.trim();
    }
    case 'NaturalLanguage':
      return condition.question ? `“${condition.question}”` : 'pergunta';
    case 'Otherwise':
      return 'caso contrário';
  }
}

const COLUMN_WIDTH = 330;
const ROW_HEIGHT = 190;

// Camadas pelo caminho mais longo a partir das etapas iniciais; a posição manual (se houver) prevalece.
export function autoLayout(steps: StepDocument[]): Record<string, Position> {
  const depth = new Map<string, number>();
  const incoming = new Map<string, string[]>();
  steps.forEach((step) => incoming.set(step.key, []));
  steps.forEach((step) =>
    (step.links ?? []).forEach((link) => incoming.get(link.to)?.push(step.key)),
  );

  const resolve = (key: string, trail: Set<string>): number => {
    if (depth.has(key)) return depth.get(key) as number;
    if (trail.has(key)) return 0; // laço (inválido): evita recursão infinita
    trail.add(key);
    const parents = incoming.get(key) ?? [];
    const value =
      parents.length === 0 ? 0 : Math.max(...parents.map((parent) => resolve(parent, trail))) + 1;
    trail.delete(key);
    depth.set(key, value);
    return value;
  };

  const rows = new Map<number, number>();
  const positions: Record<string, Position> = {};
  steps.forEach((step) => {
    const column = resolve(step.key, new Set());
    const row = rows.get(column) ?? 0;
    rows.set(column, row + 1);
    positions[step.key] = { x: column * COLUMN_WIDTH, y: row * ROW_HEIGHT };
  });
  return positions;
}

export interface Box extends Position {
  width: number;
  height: number;
}

/** Espaço mínimo, em pixels, entre um card e o vizinho. Zero: podem ficar encostados, só não um sobre o outro. */
export const CARD_GAP = 0;

const overlaps = (a: Box, b: Box, gap: number) =>
  a.x < b.x + b.width + gap &&
  a.x + a.width > b.x - gap &&
  a.y < b.y + b.height + gap &&
  a.y + a.height > b.y - gap;

/**
 * Afasta o card solto dos demais até sobrar ao menos `gap` entre eles: encosta-o no lado do vizinho em que precisa andar
 * menos (esquerda, direita, acima ou abaixo) e repete, porque o novo lugar pode bater em outro card. Sem colisão, não mexe.
 */
export function separateFromOthers(moving: Box, others: Box[], gap: number = CARD_GAP): Position {
  const current = { ...moving };

  for (let pass = 0; pass < 25; pass++) {
    const hit = others.find((other) => overlaps(current, other, gap));
    if (!hit) break;

    const options: Position[] = [
      { x: hit.x - gap - current.width, y: current.y },
      { x: hit.x + hit.width + gap, y: current.y },
      { x: current.x, y: hit.y - gap - current.height },
      { x: current.x, y: hit.y + hit.height + gap },
    ];
    const distance = (option: Position) =>
      Math.abs(option.x - current.x) + Math.abs(option.y - current.y);
    const best = options.reduce((closest, option) =>
      distance(option) < distance(closest) ? option : closest,
    );
    current.x = best.x;
    current.y = best.y;
  }

  return { x: current.x, y: current.y };
}

/** As etapas que vêm antes de `key` em algum caminho do fluxo: só os resultados delas estão disponíveis em `{etapas.…}`. */
export function ancestorsOf(steps: StepDocument[], key: string): StepDocument[] {
  const parents = new Map<string, string[]>();
  steps.forEach((step) => parents.set(step.key, []));
  steps.forEach((step) =>
    (step.links ?? []).forEach((link) => parents.get(link.to)?.push(step.key)),
  );

  const seen = new Set<string>();
  const queue = [...(parents.get(key) ?? [])];
  while (queue.length > 0) {
    const current = queue.shift() as string;
    if (current === key || seen.has(current)) continue;
    seen.add(current);
    queue.push(...(parents.get(current) ?? []));
  }
  return steps.filter((step) => seen.has(step.key));
}
