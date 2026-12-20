// Chave curta e estável que identifica uma pasta anexada na conversa com o assistente (o Claude a usa ao montar a automação).
// Sem acentos nem espaços, como as chaves que o próprio Claude escolhe nos pedidos de caminho.
export function workspaceKey(name: string, taken: string[] = []): string {
  const base =
    name
      .normalize('NFD')
      .replace(/[̀-ͯ]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '') || 'pasta';

  const used = new Set(taken.map((key) => key.toLowerCase()));
  if (!used.has(base)) return base;

  let suffix = 2;
  while (used.has(`${base}-${suffix}`)) suffix += 1;
  return `${base}-${suffix}`;
}
