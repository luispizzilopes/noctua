// Espelho, só para avisar na tela, da política de destino do backend (RN-H10, RN-H11): quem decide é o servidor, na conexão.

/** O host (e a porta efetiva) da URL, ou nulo se ela ainda tem marcadores no endereço ou não é http(s). */
export function hostOfUrl(url: string): { host: string; port: number } | null {
  const text = url.trim();
  if (text.length === 0 || text.includes('{')) return null;
  try {
    const parsed = new URL(text);
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') return null;
    const port = parsed.port ? Number(parsed.port) : parsed.protocol === 'https:' ? 443 : 80;
    return { host: parsed.hostname.replace(/^\[|\]$/g, '').toLowerCase(), port };
  } catch {
    return null;
  }
}

/** Loopback, redes privadas, link-local (inclusive metadados de nuvem) e CGNAT, escritos como IP ou "localhost". */
export function isInternalHost(host: string): boolean {
  if (host === 'localhost' || host.endsWith('.localhost')) return true;

  const mapped = host.match(/^::ffff:(\d+\.\d+\.\d+\.\d+)$/);
  const v4 = (mapped ? mapped[1] : host).match(/^(\d+)\.(\d+)\.(\d+)\.(\d+)$/);
  if (v4) {
    const [a, b] = [Number(v4[1]), Number(v4[2])];
    return (
      a === 0 ||
      a === 10 ||
      a === 127 ||
      (a === 100 && b >= 64 && b <= 127) ||
      (a === 169 && b === 254) ||
      (a === 172 && b >= 16 && b <= 31) ||
      (a === 192 && b === 168) ||
      a >= 224
    );
  }

  if (host.includes(':')) {
    return host === '::1' || host === '::' || /^f[cd]/.test(host) || /^fe[89ab]/.test(host);
  }

  return false;
}

/** "host" ou "host:porta" casa com o destino (porta ausente na entrada vale para qualquer uma). */
export function isAllowedHost(allowlist: string[], host: string, port: number): boolean {
  return allowlist.some((entry) => {
    const withPort = entry.match(/^(.*):(\d+)$/);
    const entryHost = (
      withPort && !entry.startsWith('[') && !entry.includes('::') ? withPort[1] : entry
    )
      .replace(/^\[|\]$/g, '')
      .toLowerCase();
    const entryPort = withPort && !entry.includes('::') ? Number(withPort[2]) : null;
    return entryHost === host && (entryPort === null || entryPort === port);
  });
}

/** O destino que ficaria bloqueado hoje: de rede interna e fora da allowlist. */
export function isBlockedDestination(url: string, allowlist: string[]): string | null {
  const target = hostOfUrl(url);
  if (!target || !isInternalHost(target.host)) return null;
  return isAllowedHost(allowlist, target.host, target.port)
    ? null
    : `${target.host}:${target.port}`;
}
