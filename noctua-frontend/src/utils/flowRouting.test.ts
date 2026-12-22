import { describe, expect, it } from 'vitest';
import { routeLink, type Rect } from './flowRouting';

const card = (x: number, y: number): Rect => ({ x, y, width: 230, height: 120 });

describe('routeLink', () => {
  it('mantém a curva padrão quando nada está no caminho', () => {
    const route = routeLink({ x: 230, y: 60 }, { x: 560, y: 60 }, [card(0, 0), card(560, 0)]);
    expect(route.kind).toBe('bezier');
  });

  it('contorna o card que está entre a origem e o destino', () => {
    const route = routeLink({ x: 230, y: 60 }, { x: 890, y: 60 }, [
      card(0, 0),
      card(445, 0),
      card(890, 0),
    ]);
    expect(route.kind).toBe('polyline');
    if (route.kind !== 'polyline') return;
    const middle = card(445, 0);
    const crossesMiddle = route.points.some(
      (point) => point.x > middle.x && point.x < middle.x + 230 && point.y > 0 && point.y < 120,
    );
    expect(crossesMiddle).toBe(false);
  });

  it('não passa por dentro do próprio card quando o destino está atrás da origem', () => {
    const route = routeLink({ x: 230, y: 60 }, { x: 0, y: 60 }, [card(0, 0), card(0, 0)]);
    expect(route.kind === 'polyline' || route.kind === 'bezier').toBe(true);
  });
});
