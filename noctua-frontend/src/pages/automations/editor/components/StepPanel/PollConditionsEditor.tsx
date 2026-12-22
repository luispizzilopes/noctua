import { Plus, Trash2 } from 'lucide-react';
import { Button, Input, Muted, Select, Stack } from '../../../../../components/common';
import type { Condition, ConditionOperator } from '../../../../../types/automation';
import { ConditionRow } from './StepHttpForm.styles';

interface PollConditionsEditorProps {
  /** Nome da lista para os rótulos acessíveis ("Condição de sucesso"). */
  noun: string;
  conditions: Condition[];
  /** Erros por posição (índice) vindos da API, já sem o prefixo. */
  errors?: Record<string, string>;
  /** Prefixo do caminho do erro desta lista ("polling.success"). */
  path: string;
  fieldPlaceholder?: string;
  valuePlaceholder?: string;
  onChange: (conditions: Condition[]) => void;
}

const OPERATORS: { value: ConditionOperator; label: string }[] = [
  { value: 'Equals', label: 'é igual a' },
  { value: 'NotEquals', label: 'é diferente de' },
  { value: 'GreaterThan', label: 'é maior que' },
  { value: 'GreaterThanOrEqual', label: 'é maior ou igual a' },
  { value: 'LessThan', label: 'é menor que' },
  { value: 'LessThanOrEqual', label: 'é menor ou igual a' },
  { value: 'Contains', label: 'contém' },
  { value: 'IsEmpty', label: 'está vazio' },
  { value: 'IsNotEmpty', label: 'não está vazio' },
];

export const newPollCondition = (field = ''): Condition => ({
  kind: 'Field',
  field,
  operator: 'Equals',
  value: '',
});

// Condições do polling: só o status e os campos da resposta (status, cabecalhos.nome, corpo.campo), nunca uma pergunta em
// linguagem natural (RN-H19). Campo ausente na resposta deixa a condição falsa, sem falhar a etapa.
export function PollConditionsEditor({
  noun,
  conditions,
  errors = {},
  path,
  fieldPlaceholder = 'corpo.status',
  valuePlaceholder = 'done',
  onChange,
}: PollConditionsEditorProps) {
  const set = (index: number, patch: Partial<Condition>) =>
    onChange(
      conditions.map((condition, i) => (i === index ? { ...condition, ...patch } : condition)),
    );

  return (
    <Stack $gap={8}>
      {conditions.length === 0 && <Muted>Nenhuma condição.</Muted>}
      {conditions.map((condition, index) => {
        const withoutValue =
          condition.operator === 'IsEmpty' || condition.operator === 'IsNotEmpty';
        return (
          <ConditionRow key={index}>
            <Input
              aria-label={`${noun} ${index + 1}: campo`}
              label={index === 0 ? 'Campo' : undefined}
              value={condition.field ?? ''}
              placeholder={fieldPlaceholder}
              error={errors[`${path}[${index}]`]}
              onChange={(event) => set(index, { field: event.target.value })}
            />
            <Select
              aria-label={`${noun} ${index + 1}: operador`}
              label={index === 0 ? 'Operador' : undefined}
              value={condition.operator ?? 'Equals'}
              options={OPERATORS}
              onChange={(event) =>
                set(index, { operator: event.target.value as ConditionOperator })
              }
            />
            {withoutValue ? (
              <span />
            ) : (
              <Input
                aria-label={`${noun} ${index + 1}: valor`}
                label={index === 0 ? 'Valor' : undefined}
                value={condition.value ?? ''}
                placeholder={valuePlaceholder}
                onChange={(event) => set(index, { value: event.target.value })}
              />
            )}
            <Button
              variant="danger"
              size="sm"
              aria-label={`Remover ${noun.toLowerCase()} ${index + 1}`}
              onClick={() => onChange(conditions.filter((_, i) => i !== index))}
            >
              <Trash2 size={14} />
            </Button>
          </ConditionRow>
        );
      })}
      <div>
        <Button size="sm" onClick={() => onChange([...conditions, newPollCondition()])}>
          <Plus size={13} /> Adicionar condição
        </Button>
      </div>
    </Stack>
  );
}
