import type { LogEntry } from '../types/run';

export const MAX_LOG_LINES = 2000;
export const LOG_PAGE_SIZE = 100;

export const entryKey = (entry: LogEntry) =>
  `${entry.timestamp}|${entry.stepRunId}|${entry.attempt}|${entry.type}|${JSON.stringify(entry.payload)}`;

// Junta linhas novas ao log sem duplicar (o evento ao vivo pode chegar junto da carga inicial) e
// mantém só as mais recentes quando passa do limite.
export function mergeEntries(
  existing: LogEntry[],
  incoming: LogEntry[],
  max = MAX_LOG_LINES,
): { entries: LogEntry[]; trimmed: boolean } {
  const seen = new Set(existing.map(entryKey));
  const fresh = incoming.filter((entry) => {
    const key = entryKey(entry);
    if (seen.has(key)) return false;
    seen.add(key);
    return true;
  });
  const merged = fresh.length === 0 ? existing : [...existing, ...fresh];
  if (merged.length <= max) return { entries: merged, trimmed: false };
  return { entries: merged.slice(merged.length - max), trimmed: true };
}

// Primeira página a carregar para exibir no máximo `max` linhas finais.
export function firstPageToLoad(
  totalCount: number,
  pageSize = LOG_PAGE_SIZE,
  max = MAX_LOG_LINES,
): number {
  if (totalCount <= max) return 1;
  return Math.floor((totalCount - max) / pageSize) + 1;
}

// Resume uma linha do log em texto legível, conforme o tipo.
export function describeEntry(entry: LogEntry): string {
  const p = entry.payload as Record<string, unknown>;
  const text = (value: unknown) => (typeof value === 'string' ? value : '');
  switch (entry.type) {
    case 'step-started':
      return `Etapa ${text(p.step)} iniciada${p.item !== null && p.item !== undefined ? ` (item ${Number(p.item) + 1})` : ''}${Number(p.attempt) > 1 ? ` · tentativa ${Number(p.attempt)}` : ''}`;
    case 'model':
      return `Modelo ${text(p.model)}${p.fallback ? ` (reserva ${text(p.fallback)})` : ''}${p.profile ? ` · perfil ${text(p.profile)}` : ''}`;
    case 'instruction':
      return text(p.text);
    case 'permissions':
      return p.unrestricted
        ? 'Permissões: modo sem restrições'
        : `Permissões: ${Array.isArray(p.allowed) ? p.allowed.length : 0} ferramentas liberadas, ${Array.isArray(p.denied) ? p.denied.length : 0} bloqueadas`;
    case 'artifacts': {
      const links = Array.isArray(p.links) ? p.links.length : 0;
      const files = Array.isArray(p.files) ? p.files.length : 0;
      return `Artefatos: ${files} arquivos, ${links} links${p.pullRequestUrl ? `, PR ${text(p.pullRequestUrl)}` : ''}`;
    }
    case 'started':
      return `Etapa iniciada${p.model ? ` com ${text(p.model)}` : ''}${p.resumed ? ' (retomada)' : ''}${p.unrestricted ? ' · sem restrições' : ''}`;
    case 'tool-use':
      return `${text(p.toolName)}${p.target ? ` ${text(p.target)}` : ''}`;
    case 'blocked':
      return `Bloqueado: ${text(p.toolName)}${p.target ? ` ${text(p.target)}` : ''}`;
    case 'text':
      return text(p.text ?? p.message);
    case 'usage':
      return `Uso: ${Number(p.inputTokens ?? 0)} tokens de entrada, ${Number(p.outputTokens ?? 0)} de saída${p.model ? ` (${text(p.model)})` : ''}`;
    case 'result':
      return text(p.text) || 'Resultado recebido';
    case 'error':
      return `${text(p.kind)}: ${text(p.message)}`;
    case 'model-switched':
      return `Modelo trocado: ${text(p.from)} → ${text(p.to)}`;
    case 'step-finished':
      return `Etapa finalizada (${text(p.kind)})${p.failure ? `: ${text(p.failure)}` : ''}`;
    case 'artifact-missing':
      return `Arquivo não encontrado: ${text(p.file)}`;
    case 'invalid-result':
      return 'Retorno fora do formato; pedindo correção';
    default:
      return entry.type;
  }
}
