import { useCallback, useEffect, useState } from 'react';
import type { Position } from '../utils/flowGraph';

// As posições dos nós não fazem parte do documento da automação (a API não as guarda); ficam neste
// navegador, por automação, como conveniência de quem edita. Sem posição salva, vale o layout automático.
const storageKey = (automationKey: string) => `noctua:flow:${automationKey}`;

function load(automationKey: string): Record<string, Position> {
  try {
    const raw = localStorage.getItem(storageKey(automationKey));
    return raw ? (JSON.parse(raw) as Record<string, Position>) : {};
  } catch {
    return {};
  }
}

export function useFlowPositions(automationKey: string) {
  const [positions, setPositions] = useState<Record<string, Position>>(() => load(automationKey));

  useEffect(() => {
    setPositions(load(automationKey));
  }, [automationKey]);

  const persist = useCallback(
    (next: Record<string, Position>) => {
      try {
        localStorage.setItem(storageKey(automationKey), JSON.stringify(next));
      } catch {
        // posições não persistidas: o layout automático cobre
      }
    },
    [automationKey],
  );

  const move = useCallback((key: string, position: Position) => {
    setPositions((current) => ({ ...current, [key]: position }));
  }, []);

  const commit = useCallback(() => {
    setPositions((current) => {
      persist(current);
      return current;
    });
  }, [persist]);

  const reset = useCallback(() => {
    setPositions({});
    persist({});
  }, [persist]);

  const rename = useCallback((oldKey: string, newKey: string) => {
    setPositions((current) => {
      if (!(oldKey in current)) return current;
      const { [oldKey]: moved, ...rest } = current;
      return { ...rest, [newKey]: moved };
    });
  }, []);

  return { positions, move, commit, reset, rename };
}
