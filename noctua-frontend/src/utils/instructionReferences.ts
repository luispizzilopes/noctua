import type { StepDocument, VariableDocument } from '../types/automation';
import { effectiveFields } from './fieldMentions';
import { ancestorsOf } from './flowGraph';

export type ReferenceGroup = 'Variáveis' | 'Etapas anteriores' | 'Execução';

export interface InstructionReference {
  /** O texto inserido na instrução, com as chaves. */
  insert: string;
  group: ReferenceGroup;
  /** O que esta referência vale, em uma linha. */
  detail: string;
}

const TYPE_LABEL = {
  Text: 'texto',
  Html: 'HTML',
  Number: 'número',
  Boolean: 'sim/não',
  TextList: 'lista de textos',
  ObjectList: 'lista de objetos',
} as const;

/**
 * Tudo o que a instrução da etapa pode citar com {…}: variáveis da automação, data e hora da execução, o item atual (em
 * repetições) e os resultados das etapas que vêm antes dela no fluxo, com os campos de retorno de cada uma. É a mesma regra que
 * a ativação confere (RN-S02), então o que aparece aqui não gera erro de referência.
 */
export function buildReferences(
  step: StepDocument,
  steps: StepDocument[],
  variables: VariableDocument[],
): InstructionReference[] {
  const references: InstructionReference[] = [];

  for (const variable of variables) {
    references.push({
      insert: `{${variable.name}}`,
      group: 'Variáveis',
      detail:
        variable.description ||
        (variable.defaultValue ? `padrão: ${variable.defaultValue}` : 'variável da automação'),
    });
  }

  for (const ancestor of ancestorsOf(steps, step.key)) {
    const name = ancestor.name || ancestor.key;
    references.push(
      {
        insert: `{etapas.${ancestor.key}.resumo}`,
        group: 'Etapas anteriores',
        detail: `resumo de ${name}`,
      },
      {
        insert: `{etapas.${ancestor.key}.conteudo}`,
        group: 'Etapas anteriores',
        detail: `texto completo de ${name}`,
      },
    );
    if (ancestor.actionType === 'Http' || ancestor.actionType === 'HttpPolling') {
      references.push(
        {
          insert: `{etapas.${ancestor.key}.status}`,
          group: 'Etapas anteriores',
          detail: `status HTTP de ${name} (número)`,
        },
        {
          insert: `{etapas.${ancestor.key}.corpo}`,
          group: 'Etapas anteriores',
          detail: `corpo da resposta de ${name}; use .campo para descer no JSON`,
        },
        {
          insert: `{etapas.${ancestor.key}.cabecalhos}`,
          group: 'Etapas anteriores',
          detail: `cabeçalhos da resposta de ${name}`,
        },
        {
          insert: `{etapas.${ancestor.key}.duracao_ms}`,
          group: 'Etapas anteriores',
          detail: `duração da requisição de ${name} (ms)`,
        },
      );
    }
    if (ancestor.actionType === 'HttpPolling') {
      references.push(
        {
          insert: `{etapas.${ancestor.key}.consultas}`,
          group: 'Etapas anteriores',
          detail: `quantas consultas ${name} fez (número)`,
        },
        {
          insert: `{etapas.${ancestor.key}.sem_resposta}`,
          group: 'Etapas anteriores',
          detail: `${name} venceu sem resposta (sim/não)`,
        },
      );
    }

    if (ancestor.actionType === 'HttpCallback') {
      references.push(
        {
          insert: `{etapas.${ancestor.key}.corpo}`,
          group: 'Etapas anteriores',
          detail: `corpo recebido no callback de ${name}; use .campo para descer no JSON`,
        },
        {
          insert: `{etapas.${ancestor.key}.cabecalhos}`,
          group: 'Etapas anteriores',
          detail: `cabeçalhos recebidos no callback de ${name}`,
        },
        {
          insert: `{etapas.${ancestor.key}.query}`,
          group: 'Etapas anteriores',
          detail: `parâmetros da URL do callback de ${name}`,
        },
        {
          insert: `{etapas.${ancestor.key}.recebido_em}`,
          group: 'Etapas anteriores',
          detail: `quando o callback de ${name} chegou`,
        },
        {
          insert: `{etapas.${ancestor.key}.sem_resposta}`,
          group: 'Etapas anteriores',
          detail: `${name} venceu sem resposta (sim/não)`,
        },
      );
    }

    for (const field of effectiveFields(ancestor).filter((f) => f.name)) {
      references.push({
        insert: `{etapas.${ancestor.key}.${field.name}}`,
        group: 'Etapas anteriores',
        detail: `${field.name} de ${name} (${TYPE_LABEL[field.type]})`,
      });
    }
  }

  references.push(
    { insert: '{execucao.data}', group: 'Execução', detail: 'data da execução (AAAA-MM-DD)' },
    { insert: '{execucao.hora}', group: 'Execução', detail: 'hora da execução (HH:mm)' },
  );
  if (step.repeat)
    references.push({ insert: '{item}', group: 'Execução', detail: 'o item atual da repetição' });

  return references;
}
