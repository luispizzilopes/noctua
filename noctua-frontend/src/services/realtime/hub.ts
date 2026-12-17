import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';
import { domains } from '../../data/domains';
import { getToken } from '../api/api';

// Reconexão sem limite de tentativas, com espera crescente de até 10 s.
const retryDelays = (attempt: number) => Math.min(10_000, 1_000 * 2 ** attempt);

export function createHubConnection(): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(domains.hub, { accessTokenFactory: () => getToken() ?? '' })
    .withAutomaticReconnect({
      nextRetryDelayInMilliseconds: (ctx) => retryDelays(ctx.previousRetryCount),
    })
    .configureLogging(LogLevel.Warning)
    .build();
}
