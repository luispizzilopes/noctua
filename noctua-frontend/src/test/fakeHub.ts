import { vi } from 'vitest';

// Conexão SignalR falsa: permite disparar eventos e simular queda/retorno sem rede.
export class FakeHubConnection {
  state = 'Disconnected';
  private handlers = new Map<string, (payload: unknown) => void>();
  private reconnecting: (() => void)[] = [];
  private reconnected: (() => void)[] = [];
  private closed: (() => void)[] = [];

  on = vi.fn((event: string, handler: (payload: unknown) => void) => {
    this.handlers.set(event, handler);
  });
  onreconnecting = vi.fn((cb: () => void) => this.reconnecting.push(cb));
  onreconnected = vi.fn((cb: () => void) => this.reconnected.push(cb));
  onclose = vi.fn((cb: () => void) => this.closed.push(cb));
  start = vi.fn(async () => {
    this.state = 'Connected';
  });
  stop = vi.fn(async () => {
    this.state = 'Disconnected';
  });

  emit(event: string, payload: unknown) {
    this.handlers.get(event)?.(payload);
  }
  simulateReconnecting() {
    this.reconnecting.forEach((cb) => cb());
  }
  simulateReconnected() {
    this.reconnected.forEach((cb) => cb());
  }
  simulateClosed() {
    this.closed.forEach((cb) => cb());
  }
}
