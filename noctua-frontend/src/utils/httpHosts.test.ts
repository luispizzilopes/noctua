import { describe, expect, it } from 'vitest';
import { hostOfUrl, isAllowedHost, isBlockedDestination, isInternalHost } from './httpHosts';

describe('httpHosts', () => {
  it.each([
    ['localhost', true],
    ['127.0.0.1', true],
    ['10.0.0.5', true],
    ['172.16.0.1', true],
    ['172.32.0.1', false],
    ['192.168.0.10', true],
    ['169.254.169.254', true],
    ['100.64.0.1', true],
    ['100.128.0.1', false],
    ['::1', true],
    ['::ffff:127.0.0.1', true],
    ['fd00::1', true],
    ['api.exemplo.com', false],
    ['8.8.8.8', false],
  ])('%s é de rede interna? %s', (host, internal) => {
    expect(isInternalHost(host)).toBe(internal);
  });

  it('lê host e porta efetiva da URL e ignora o que tem marcador ou outro esquema', () => {
    expect(hostOfUrl('https://API.exemplo.com/x')).toEqual({ host: 'api.exemplo.com', port: 443 });
    expect(hostOfUrl('http://localhost:3000/x')).toEqual({ host: 'localhost', port: 3000 });
    expect(hostOfUrl('http://{base}/x')).toBeNull();
    expect(hostOfUrl('ftp://servidor/arquivo')).toBeNull();
    expect(hostOfUrl('')).toBeNull();
  });

  it('a allowlist casa host e porta sem ampliar', () => {
    const list = ['localhost:3000', 'interno.local'];
    expect(isAllowedHost(list, 'localhost', 3000)).toBe(true);
    expect(isAllowedHost(list, 'localhost', 3001)).toBe(false);
    expect(isAllowedHost(list, 'interno.local', 8080)).toBe(true);
  });

  it('só marca como bloqueado o destino interno fora da lista', () => {
    expect(isBlockedDestination('http://localhost:3000/x', [])).toBe('localhost:3000');
    expect(isBlockedDestination('http://localhost:3000/x', ['localhost:3000'])).toBeNull();
    expect(isBlockedDestination('https://api.exemplo.com/x', [])).toBeNull();
  });
});
