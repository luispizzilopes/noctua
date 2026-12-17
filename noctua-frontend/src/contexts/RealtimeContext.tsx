import { HubConnectionState, type HubConnection } from '@microsoft/signalr';
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { createHubConnection } from '../services/realtime/hub';
import { instanceService } from '../services/instance/instanceService';
import { REALTIME_EVENTS, type RealtimeEventMap, type RealtimeEventName } from '../types/realtime';

export type ConnectionStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

type Handler<E extends RealtimeEventName> = (payload: RealtimeEventMap[E]) => void;

interface RealtimeContextValue {
  status: ConnectionStatus;
  // Incrementa a cada reconexão; telas ao vivo recarregam por REST quando muda (eventos podem ter sido perdidos).
  epoch: number;
  subscribe: <E extends RealtimeEventName>(event: E, handler: Handler<E>) => () => void;
}

const RealtimeContext = createContext<RealtimeContextValue | null>(null);

const RESTART_DELAY_MS = 2_000;
const CLOSE_CHECK_DELAY_MS = 500;

export function RealtimeProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<ConnectionStatus>('connecting');
  const [epoch, setEpoch] = useState(0);
  const handlers = useRef(new Map<RealtimeEventName, Set<(payload: never) => void>>());

  useEffect(() => {
    let disposed = false;
    let restartTimer: number | undefined;
    const connection: HubConnection = createHubConnection();

    for (const event of REALTIME_EVENTS) {
      connection.on(event, (payload: unknown) => {
        handlers.current.get(event)?.forEach((handler) => handler(payload as never));
      });
    }

    const start = async () => {
      if (disposed) return;
      setStatus('connecting');
      try {
        await connection.start();
        if (disposed) return;
        setStatus('connected');
        setEpoch((current) => current + 1);
      } catch {
        if (!disposed) scheduleRestart();
      }
    };

    const scheduleRestart = () => {
      setStatus('disconnected');
      restartTimer = window.setTimeout(start, RESTART_DELAY_MS);
    };

    connection.onreconnecting(() => !disposed && setStatus('reconnecting'));
    connection.onreconnected(() => {
      if (disposed) return;
      setStatus('connected');
      setEpoch((current) => current + 1);
    });
    // Fechou sem reconectar sozinho (ex.: token rotacionado). Uma chamada autenticada decide: 401 leva a /setup
    // pelo interceptor; se o token ainda vale, a conexão é refeita.
    connection.onclose(async () => {
      if (disposed) return;
      setStatus('disconnected');
      // Dá tempo de quem rotacionou o token guardar o novo antes de conferir o acesso.
      await new Promise((resolve) => window.setTimeout(resolve, CLOSE_CHECK_DELAY_MS));
      if (disposed) return;
      try {
        await instanceService.checkAccess();
      } catch {
        // 401 já tratado pelo interceptor; falha de rede cai no reinício abaixo
      }
      if (!disposed) scheduleRestart();
    });

    start();

    return () => {
      disposed = true;
      window.clearTimeout(restartTimer);
      if (connection.state !== HubConnectionState.Disconnected) connection.stop();
    };
  }, []);

  const subscribe = useCallback(<E extends RealtimeEventName>(event: E, handler: Handler<E>) => {
    const set = handlers.current.get(event) ?? new Set();
    set.add(handler as (payload: never) => void);
    handlers.current.set(event, set);
    return () => {
      set.delete(handler as (payload: never) => void);
    };
  }, []);

  const value = useMemo(() => ({ status, epoch, subscribe }), [status, epoch, subscribe]);

  return <RealtimeContext.Provider value={value}>{children}</RealtimeContext.Provider>;
}

export function useRealtime() {
  const ctx = useContext(RealtimeContext);
  if (!ctx) throw new Error('useRealtime deve ser usado dentro de RealtimeProvider');
  return ctx;
}

// Assina um evento do hub durante a vida do componente.
export function useRealtimeEvent<E extends RealtimeEventName>(event: E, handler: Handler<E>) {
  const { subscribe } = useRealtime();
  const latest = useRef(handler);
  latest.current = handler;

  useEffect(() => subscribe(event, (payload) => latest.current(payload)), [event, subscribe]);
}

// Executa `callback` a cada reconexão do hub (não na primeira conexão).
export function useOnReconnect(callback: () => void) {
  const { epoch } = useRealtime();
  const latest = useRef(callback);
  latest.current = callback;
  const first = useRef(epoch);

  useEffect(() => {
    if (epoch !== first.current && epoch > 1) latest.current();
  }, [epoch]);
}
