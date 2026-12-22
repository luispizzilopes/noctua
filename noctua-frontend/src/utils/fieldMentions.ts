import type { ActionType, ReturnField, ReturnFieldType, StepDocument } from '../types/automation';

// Convenção de leitura: "@nome" na instrução aponta para o campo de retorno "nome" da mesma etapa. É só uma ajuda de edição
// e de leitura para o Claude (o pedido de retorno o avisa); o conteúdo da instrução não é reescrito.
//
// Nomes seguem a regra dos campos (minúsculas, números e _). Para não confundir com texto comum ou de código, não conta quando
// "@" vem colado a outra palavra (e-mails), nem quando o nome é seguido de "/" ou "-" (pacotes como @types/node).
const MENTION = /(?<![\w@./\\-])@([a-z][a-z0-9_]*)(?![\w/@-]|\.\w)/g;

// {variavel}, {item}, {etapas.chave.campo}, {execucao.data}, {segredos.NOME}
const REFERENCE = /\{[A-Za-z][\w.]*\}/g;

export interface Mention {
  name: string;
  start: number;
  end: number;
}

export function findMentions(text: string): Mention[] {
  return [...text.matchAll(MENTION)].map((match) => ({
    name: match[1],
    start: match.index,
    end: match.index + match[0].length,
  }));
}

export const mentionedNames = (text: string): string[] => [
  ...new Set(findMentions(text).map((mention) => mention.name)),
];

/** Citados na instrução mas ainda não definidos no retorno. */
export function unknownMentions(text: string, fields: ReturnField[]): string[] {
  const known = new Set(fields.map((field) => field.name));
  return mentionedNames(text).filter((name) => !known.has(name));
}

export type SegmentKind = 'text' | 'field' | 'unknown' | 'reference';

export interface Segment {
  text: string;
  kind: SegmentKind;
}

/** Quebra o texto em trechos para destacar menções de campo e referências {…} sem alterar uma letra. */
export function segments(text: string, fields: ReturnField[]): Segment[] {
  const known = new Set(fields.map((field) => field.name));
  const marks: (Mention & { kind: SegmentKind })[] = [
    ...findMentions(text).map((mention) => ({
      ...mention,
      kind: (known.has(mention.name) ? 'field' : 'unknown') as SegmentKind,
    })),
    ...[...text.matchAll(REFERENCE)].map((match) => ({
      name: match[0],
      start: match.index,
      end: match.index + match[0].length,
      kind: 'reference' as SegmentKind,
    })),
  ].sort((a, b) => a.start - b.start);

  const result: Segment[] = [];
  let cursor = 0;
  for (const mark of marks) {
    if (mark.start < cursor) continue;
    if (mark.start > cursor) result.push({ text: text.slice(cursor, mark.start), kind: 'text' });
    result.push({ text: text.slice(mark.start, mark.end), kind: mark.kind });
    cursor = mark.end;
  }
  if (cursor < text.length) result.push({ text: text.slice(cursor), kind: 'text' });
  return result;
}

const NUMBER_HINT = /^(total|qtd|quantidade|numero|contagem|count)(_|$)|(_total|_qtd|_quantidade)$/;
const BOOLEAN_HINT = /^(tem|possui|houve|ha|existe|is|has|precisa)_|^(sucesso|aprovado)$/;
const LIST_HINT = /^(lista|itens|arquivos|links|fontes)(_|$)|_(lista|itens)$/;

/** Tipo mais provável para um campo novo, pelo nome (o usuário confirma ou troca). */
export function guessFieldType(name: string): ReturnFieldType {
  if (NUMBER_HINT.test(name)) return 'Number';
  if (BOOLEAN_HINT.test(name)) return 'Boolean';
  if (LIST_HINT.test(name)) return 'TextList';
  return 'Text';
}

/**
 * O retorno esperado de cada tipo de ação quando a etapa não define campos próprios. Espelha o catálogo do backend
 * (ActionTypeCatalog): serve só para mostrar e sugerir; quem decide na execução é o servidor.
 */
export const defaultReturnFields: Record<ActionType, ReturnField[]> = {
  WebResearch: [
    { name: 'itens', type: 'TextList' },
    { name: 'fontes', type: 'TextList' },
  ],
  DataCollection: [
    { name: 'dados', type: 'ObjectList' },
    { name: 'fontes', type: 'TextList' },
  ],
  Files: [{ name: 'arquivos', type: 'TextList' }],
  Code: [
    { name: 'branch', type: 'Text' },
    { name: 'link_pr', type: 'Text' },
    { name: 'status_testes', type: 'Text' },
  ],
  Planning: [{ name: 'plano', type: 'Text' }],
  Script: [
    { name: 'saida', type: 'Text' },
    { name: 'interpretacao', type: 'Text' },
  ],
  Free: [],
  Email: [
    { name: 'assunto', type: 'Text' },
    { name: 'destinatarios', type: 'TextList' },
  ],
  // Os campos declarados são lidos do corpo JSON da resposta; status, cabeçalhos, corpo e duração são sempre devolvidos (RN-H08).
  Http: [],
  HttpPolling: [],
  // O corpo recebido no callback é o retorno; os campos declarados são lidos de `corpo.<nome>` (RN-H33).
  HttpCallback: [],
};

/** Os campos que a etapa devolve de fato: os dela ou, sem nenhum definido, os do tipo de ação. */
export const effectiveFields = (
  step: Pick<StepDocument, 'returnFields' | 'actionType'>,
): ReturnField[] => step.returnFields ?? defaultReturnFields[step.actionType] ?? [];

/** Acrescenta um campo ao retorno; se a etapa ainda usava o padrão do tipo, o padrão vira o ponto de partida. */
export function withNewField(
  step: Pick<StepDocument, 'returnFields' | 'actionType'>,
  name: string,
): ReturnField[] {
  const current = effectiveFields(step);
  if (current.some((field) => field.name === name)) return current;
  return [...current, { name, type: guessFieldType(name), description: null }];
}

const EXAMPLE: Record<ReturnFieldType, unknown> = {
  Text: 'texto',
  Html: '<!DOCTYPE html><html>...</html>',
  Number: 0,
  Boolean: true,
  TextList: ['item 1', 'item 2'],
  ObjectList: [{ chave: 'valor' }],
};

/** O bloco que o Claude é pedido a devolver, com os campos da etapa (mesmo formato do contrato do backend). */
export function exampleResult(fields: ReturnField[]): string {
  const campos = Object.fromEntries(
    fields.filter((f) => f.name).map((f) => [f.name, EXAMPLE[f.type]]),
  );
  return JSON.stringify(
    {
      status: 'sucesso',
      resumo: '…',
      conteudo: '…',
      artefatos: { arquivos: [], links: [] },
      campos,
    },
    null,
    2,
  );
}
