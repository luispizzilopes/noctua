import { AtSign, Check, Plus, Trash2 } from 'lucide-react';
import { Button, Input, Muted, Row, Select, Stack } from '../../../../../components/common';
import { actionTypes } from '../../../../../data/actionTypes';
import type { ReturnField, ReturnFieldType, StepDocument } from '../../../../../types/automation';
import {
  effectiveFields,
  exampleResult,
  mentionedNames,
  unknownMentions,
  withNewField,
} from '../../../../../utils/fieldMentions';
import { KEY_PATTERN } from '../../../../../utils/flowGraph';
import { Suggestion } from './InstructionEditor.styles';
import { FieldCard, FieldGrid, FieldHead, FieldWide, MentionChip } from './StepPanel.styles';

const TYPE_OPTIONS: { value: ReturnFieldType; label: string }[] = [
  { value: 'Text', label: 'Texto' },
  { value: 'Number', label: 'Número' },
  { value: 'Html', label: 'HTML (corpo de e-mail)' },
  { value: 'Boolean', label: 'Sim/Não' },
  { value: 'TextList', label: 'Lista de textos' },
  { value: 'ObjectList', label: 'Lista de objetos' },
];

const TYPE_LABEL = Object.fromEntries(
  TYPE_OPTIONS.map((option) => [option.value, option.label.toLowerCase()]),
);

interface ReturnFieldsEditorProps {
  step: StepDocument;
  onChange: (patch: Partial<StepDocument>) => void;
}

// Campos que a etapa devolve além do retorno padrão (RN-S12, RN-S13); o Claude é pedido nesse formato. Na instrução, "@nome"
// aponta para o campo de mesmo nome: aqui se vê quais já foram citados e o que a instrução cita sem existir.
export function ReturnFieldsEditor({ step, onChange }: ReturnFieldsEditorProps) {
  const custom = step.returnFields !== null && step.returnFields !== undefined;
  const list = effectiveFields(step);
  const mentioned = new Set(mentionedNames(step.instruction));
  const missing = unknownMentions(step.instruction, list);
  const typeName = actionTypes[step.actionType].label;

  const setFields = (returnFields: ReturnField[] | null) => onChange({ returnFields });
  const set = (index: number, patch: Partial<ReturnField>) =>
    setFields(list.map((field, i) => (i === index ? { ...field, ...patch } : field)));

  // "Citar" acrescenta @campo ao fim da instrução (o cursor não está aqui); o editor da aba Instrução mostra o resultado.
  function mention(name: string) {
    const text = step.instruction;
    const lead = text === '' || /\s$/.test(text) ? '' : ' ';
    onChange({ instruction: `${text}${lead}@${name}` });
  }

  const nameError = (field: ReturnField, index: number) => {
    if (!field.name) return null;
    if (!KEY_PATTERN.test(field.name))
      return 'Letra minúscula inicial; só minúsculas, números e _.';
    if (list.some((other, i) => i !== index && other.name === field.name))
      return 'Já existe um campo com esse nome.';
    return null;
  };

  if (
    step.actionType === 'Http' ||
    step.actionType === 'HttpPolling' ||
    step.actionType === 'HttpCallback'
  )
    return <HttpReturnFields step={step} onChange={onChange} />;

  return (
    <Stack $gap={12}>
      <Muted>
        Os campos são o que as etapas seguintes recebem (<code>{'{etapas.chave.campo}'}</code>), o
        que as condições comparam e o que a repetição por item percorre. O Claude é pedido a
        devolver cada um; fora do formato, ele tenta de novo. Na instrução, escreva{' '}
        <MentionChip>@nome</MentionChip> para apontar para um campo.
      </Muted>

      {missing.map((name) => (
        <Suggestion key={name} role="status">
          <span>
            A instrução cita <MentionChip>@{name}</MentionChip>, que ainda não é um campo.
          </span>
          <Button size="sm" onClick={() => setFields(withNewField(step, name))}>
            <Plus size={13} /> Criar campo
          </Button>
        </Suggestion>
      ))}

      {!custom ? (
        <Stack $gap={8}>
          <Muted>
            {list.length > 0
              ? `Retorno esperado do tipo "${typeName}". Estes campos já valem e podem ser citados na instrução:`
              : `O tipo "${typeName}" não define campos: o texto da resposta vira o conteúdo da etapa.`}
          </Muted>
          {list.length > 0 && (
            <Row $wrap $gap={6}>
              {list.map((field) => (
                <MentionChip
                  key={field.name}
                  $used={mentioned.has(field.name)}
                  title={TYPE_LABEL[field.type]}
                >
                  @{field.name}
                </MentionChip>
              ))}
            </Row>
          )}
        </Stack>
      ) : (
        list.map((field, index) => {
          const used = field.name !== '' && mentioned.has(field.name);
          return (
            <FieldCard key={index}>
              <FieldHead>
                <Row $wrap $gap={8}>
                  <MentionChip $used={used}>@{field.name || 'sem_nome'}</MentionChip>
                  {field.name &&
                    (used ? (
                      <span>
                        <Check size={11} aria-hidden="true" /> citado na instrução
                      </span>
                    ) : (
                      <span>não citado na instrução</span>
                    ))}
                </Row>
                <Row $gap={6}>
                  {field.name && !used && (
                    <Button size="sm" onClick={() => mention(field.name)}>
                      <AtSign size={13} /> Citar
                    </Button>
                  )}
                  <Button
                    size="sm"
                    variant="danger"
                    aria-label="Remover campo"
                    onClick={() => setFields(list.filter((_, i) => i !== index))}
                  >
                    <Trash2 size={13} />
                  </Button>
                </Row>
              </FieldHead>
              <FieldGrid>
                <Input
                  label="Nome"
                  placeholder="relatorio"
                  value={field.name}
                  error={nameError(field, index)}
                  onChange={(e) => set(index, { name: e.target.value })}
                />
                <Select
                  label="Tipo"
                  value={field.type}
                  onChange={(e) => set(index, { type: e.target.value as ReturnFieldType })}
                  options={TYPE_OPTIONS}
                />
                {field.type === 'Number' && (
                  <>
                    <Input
                      label="Mínimo"
                      type="number"
                      value={field.min ?? ''}
                      onChange={(e) =>
                        set(index, { min: e.target.value === '' ? null : Number(e.target.value) })
                      }
                    />
                    <Input
                      label="Máximo"
                      type="number"
                      value={field.max ?? ''}
                      onChange={(e) =>
                        set(index, { max: e.target.value === '' ? null : Number(e.target.value) })
                      }
                    />
                  </>
                )}
                <FieldWide>
                  <Input
                    label="Descrição"
                    placeholder="O que este campo contém (o Claude lê isto)"
                    value={field.description ?? ''}
                    onChange={(e) => set(index, { description: e.target.value || null })}
                  />
                </FieldWide>
              </FieldGrid>
            </FieldCard>
          );
        })
      )}

      <Row $wrap $gap={8}>
        {!custom && list.length > 0 && (
          <Button size="sm" onClick={() => setFields(list)}>
            Personalizar campos
          </Button>
        )}
        <Button size="sm" onClick={() => setFields([...list, { name: '', type: 'Text' }])}>
          <Plus size={13} /> Adicionar campo
        </Button>
        {custom && (
          <Button size="sm" onClick={() => setFields(null)}>
            Voltar ao padrão do tipo
          </Button>
        )}
      </Row>

      <details>
        <summary>O que o Claude devolve</summary>
        <Stack $gap={6}>
          <Muted>
            Ao terminar, ele escreve um bloco assim e o Noctua lê só o que está em{' '}
            <code>campos</code>. O texto livre antes do bloco não vira campo.
          </Muted>
          <pre style={{ margin: 0, overflow: 'auto' }}>
            <code>{exampleResult(list)}</code>
          </pre>
        </Stack>
      </details>
    </Stack>
  );
}

// Na etapa HTTP não há Claude: os campos são lidos do corpo JSON da resposta e conferidos (tipo e faixa); campo ausente ou de
// tipo errado falha a etapa com "retorno inválido" e o caminho do erro (RN-H08).
function HttpReturnFields({ step, onChange }: ReturnFieldsEditorProps) {
  const list = step.returnFields ?? [];
  const setFields = (returnFields: ReturnField[]) => onChange({ returnFields });
  const set = (index: number, patch: Partial<ReturnField>) =>
    setFields(list.map((field, i) => (i === index ? { ...field, ...patch } : field)));
  const reserved = [
    'status',
    'cabecalhos',
    'corpo',
    'duracao_ms',
    'consultas',
    'query',
    'recebido_em',
    'sem_resposta',
    'resumo',
    'conteudo',
    'artefatos',
  ];

  const nameError = (field: ReturnField, index: number) => {
    if (!field.name) return null;
    if (!KEY_PATTERN.test(field.name))
      return 'Letra minúscula inicial; só minúsculas, números e _.';
    if (reserved.includes(field.name)) return 'Este nome já faz parte do retorno da etapa HTTP.';
    if (list.some((other, i) => i !== index && other.name === field.name))
      return 'Já existe um campo com esse nome.';
    return null;
  };

  return (
    <Stack $gap={12}>
      <Muted>
        Sempre disponíveis: <MentionChip>status</MentionChip> <MentionChip>cabecalhos</MentionChip>{' '}
        <MentionChip>corpo</MentionChip> <MentionChip>duracao_ms</MentionChip>. Use{' '}
        <code>{'{etapas.chave.corpo.campo}'}</code> para descer no JSON da resposta. Os campos
        abaixo são lidos do corpo (<code>corpo.nome</code>) e conferidos; um campo ausente ou de
        tipo errado falha a etapa com "retorno inválido". Só eles ficam no histórico, além de um
        resumo.
      </Muted>
      {list.map((field, index) => (
        <FieldCard key={index}>
          <FieldHead>
            <MentionChip>corpo.{field.name || 'sem_nome'}</MentionChip>
            <Button
              size="sm"
              variant="danger"
              aria-label="Remover campo"
              onClick={() => setFields(list.filter((_, i) => i !== index))}
            >
              <Trash2 size={13} />
            </Button>
          </FieldHead>
          <FieldGrid>
            <Input
              label="Nome"
              placeholder="id"
              value={field.name}
              error={nameError(field, index)}
              onChange={(e) => set(index, { name: e.target.value })}
            />
            <Select
              label="Tipo"
              value={field.type}
              onChange={(e) => set(index, { type: e.target.value as ReturnFieldType })}
              options={TYPE_OPTIONS}
            />
            {field.type === 'Number' && (
              <>
                <Input
                  label="Mínimo"
                  type="number"
                  value={field.min ?? ''}
                  onChange={(e) =>
                    set(index, { min: e.target.value === '' ? null : Number(e.target.value) })
                  }
                />
                <Input
                  label="Máximo"
                  type="number"
                  value={field.max ?? ''}
                  onChange={(e) =>
                    set(index, { max: e.target.value === '' ? null : Number(e.target.value) })
                  }
                />
              </>
            )}
          </FieldGrid>
        </FieldCard>
      ))}
      <div>
        <Button size="sm" onClick={() => setFields([...list, { name: '', type: 'Text' }])}>
          <Plus size={13} /> Adicionar campo
        </Button>
      </div>
    </Stack>
  );
}
