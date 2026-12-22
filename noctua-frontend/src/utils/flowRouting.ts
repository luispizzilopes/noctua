import type { Position } from './flowGraph';

// Roteamento das ligações: a curva padrão passa por cima dos cards que estão no meio do caminho. Aqui, se a curva
// bate em algum card, a ligação vira um traçado ortogonal que contorna os cards (grafo de visibilidade entre os cantos).

export interface Rect {
  x: number;
  y: number;
  width: number;
  height: number;
}

/** Folga entre a linha e a borda de um card. */
export const ROUTE_PADDING = 14;
/** Trecho reto que sai do card de origem (e entra no de destino) antes de contornar. */
const STUB = ROUTE_PADDING + 12;
const CORNER_RADIUS = 10;
const BEND_COST = 30;

const inflate = (rect: Rect, by: number): Rect => ({
  x: rect.x - by,
  y: rect.y - by,
  width: rect.width + by * 2,
  height: rect.height + by * 2,
});

const contains = (rect: Rect, point: Position) =>
  point.x > rect.x &&
  point.x < rect.x + rect.width &&
  point.y > rect.y &&
  point.y < rect.y + rect.height;

// O segmento atravessa o interior do retângulo? (tocar a borda é permitido: é por ela que a linha contorna)
function segmentCrosses(a: Position, b: Position, rect: Rect): boolean {
  let t0 = 0;
  let t1 = 1;
  const dx = b.x - a.x;
  const dy = b.y - a.y;
  const edges: [number, number][] = [
    [-dx, a.x - rect.x],
    [dx, rect.x + rect.width - a.x],
    [-dy, a.y - rect.y],
    [dy, rect.y + rect.height - a.y],
  ];
  for (const [p, q] of edges) {
    if (p === 0) {
      if (q <= 0) return false;
      continue;
    }
    const r = q / p;
    if (p < 0) {
      if (r >= t1) return false;
      if (r > t0) t0 = r;
    } else {
      if (r <= t0) return false;
      if (r < t1) t1 = r;
    }
  }
  return t1 - t0 > 1e-6;
}

/** Os mesmos pontos de controle que o React Flow usa para a curva de uma saída à direita para uma entrada à esquerda. */
function bezierPoints(source: Position, target: Position, samples = 40): Position[] {
  const offset = (target.x - source.x) / 2;
  const c1 = { x: source.x + offset, y: source.y };
  const c2 = { x: target.x - offset, y: target.y };
  return Array.from({ length: samples + 1 }, (_, index) => {
    const t = index / samples;
    const u = 1 - t;
    return {
      x: u ** 3 * source.x + 3 * u * u * t * c1.x + 3 * u * t * t * c2.x + t ** 3 * target.x,
      y: u ** 3 * source.y + 3 * u * u * t * c1.y + 3 * u * t * t * c2.y + t ** 3 * target.y,
    };
  });
}

export type Route = { kind: 'bezier' } | { kind: 'polyline'; points: Position[] };

/**
 * `obstacles` são todos os cards do diagrama, inclusive o de origem e o de destino (a linha também não pode atravessar
 * o próprio card). Sem colisão devolve a curva padrão; com colisão, o caminho mais curto que contorna os cards.
 */
export function routeLink(source: Position, target: Position, obstacles: Rect[]): Route {
  const blockers = obstacles.map((rect) => inflate(rect, ROUTE_PADDING));

  const forward = target.x - source.x > STUB * 2;
  if (forward) {
    const curve = bezierPoints(source, target);
    // Os cards da ponta tocam a curva por definição (ela nasce na borda deles): só vale o que entra no interior.
    const clear = obstacles.every((rect) => {
      const isEnd =
        Math.abs(source.x - (rect.x + rect.width)) < 2 || Math.abs(target.x - rect.x) < 2;
      const box = isEnd ? rect : inflate(rect, 4);
      return !curve.some((point) => contains(box, point));
    });
    if (clear) return { kind: 'bezier' };
  }

  const start = { x: source.x + STUB, y: source.y };
  const end = { x: target.x - STUB, y: target.y };
  const nodes: Position[] = [start, end];
  for (const blocker of blockers) {
    nodes.push(
      { x: blocker.x, y: blocker.y },
      { x: blocker.x + blocker.width, y: blocker.y },
      { x: blocker.x, y: blocker.y + blocker.height },
      { x: blocker.x + blocker.width, y: blocker.y + blocker.height },
    );
  }
  // Pontos dentro de outro card (cantos de cards encostados) não servem de passagem.
  const usable = nodes.filter(
    (node, index) => index < 2 || !blockers.some((blocker) => contains(blocker, node)),
  );

  const visible = (a: Position, b: Position) =>
    !blockers.some((blocker) => segmentCrosses(a, b, blocker));

  // Dijkstra com custo de curva: prefere caminhos com poucos cantos.
  const count = usable.length;
  const distance = new Map<string, number>();
  const previous = new Map<string, string | null>();
  const keyOf = (index: number, via: number) => `${index}:${via}`;
  const queue: { index: number; via: number; cost: number }[] = [{ index: 0, via: -1, cost: 0 }];
  distance.set(keyOf(0, -1), 0);
  previous.set(keyOf(0, -1), null);
  let finalKey: string | null = null;

  while (queue.length > 0) {
    queue.sort((a, b) => a.cost - b.cost);
    const current = queue.shift() as { index: number; via: number; cost: number };
    const currentKey = keyOf(current.index, current.via);
    if (current.cost > (distance.get(currentKey) ?? Infinity)) continue;
    if (current.index === 1) {
      finalKey = currentKey;
      break;
    }
    for (let next = 0; next < count; next++) {
      if (next === current.index) continue;
      const a = usable[current.index];
      const b = usable[next];
      if (!visible(a, b)) continue;
      const turns =
        current.via >= 0 &&
        (usable[current.via].x - a.x) * (b.y - a.y) -
          (usable[current.via].y - a.y) * (b.x - a.x) !==
          0
          ? BEND_COST
          : 0;
      const cost = current.cost + Math.hypot(b.x - a.x, b.y - a.y) + turns;
      const nextKey = keyOf(next, current.index);
      if (cost < (distance.get(nextKey) ?? Infinity)) {
        distance.set(nextKey, cost);
        previous.set(nextKey, currentKey);
        queue.push({ index: next, via: current.index, cost });
      }
    }
  }

  if (finalKey === null) return { kind: 'bezier' };

  const middle: Position[] = [];
  for (let key: string | null = finalKey; key !== null; key = previous.get(key) ?? null) {
    middle.unshift(usable[Number(key.split(':')[0])]);
  }
  return { kind: 'polyline', points: [source, ...middle, target] };
}

/** Caminho SVG da polilinha com os cantos arredondados. */
export function polylinePath(points: Position[]): string {
  if (points.length === 0) return '';
  let path = `M ${points[0].x} ${points[0].y}`;
  for (let index = 1; index < points.length - 1; index++) {
    const before = points[index - 1];
    const corner = points[index];
    const after = points[index + 1];
    const lengthIn = Math.hypot(corner.x - before.x, corner.y - before.y);
    const lengthOut = Math.hypot(after.x - corner.x, after.y - corner.y);
    const radius = Math.min(CORNER_RADIUS, lengthIn / 2, lengthOut / 2);
    if (radius <= 0) continue;
    const enter = {
      x: corner.x + ((before.x - corner.x) / lengthIn) * radius,
      y: corner.y + ((before.y - corner.y) / lengthIn) * radius,
    };
    const leave = {
      x: corner.x + ((after.x - corner.x) / lengthOut) * radius,
      y: corner.y + ((after.y - corner.y) / lengthOut) * radius,
    };
    path += ` L ${enter.x} ${enter.y} Q ${corner.x} ${corner.y} ${leave.x} ${leave.y}`;
  }
  const last = points[points.length - 1];
  return `${path} L ${last.x} ${last.y}`;
}

/** Ponto na metade do comprimento da polilinha, onde o rótulo da ligação fica. */
export function polylineMidpoint(points: Position[]): Position {
  const lengths = points
    .slice(1)
    .map((point, i) => Math.hypot(point.x - points[i].x, point.y - points[i].y));
  let remaining = lengths.reduce((sum, length) => sum + length, 0) / 2;
  for (let index = 0; index < lengths.length; index++) {
    if (remaining <= lengths[index] || index === lengths.length - 1) {
      const ratio = lengths[index] === 0 ? 0 : remaining / lengths[index];
      return {
        x: points[index].x + (points[index + 1].x - points[index].x) * ratio,
        y: points[index].y + (points[index + 1].y - points[index].y) * ratio,
      };
    }
    remaining -= lengths[index];
  }
  return points[0];
}
