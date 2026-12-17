import { ArrowDown, ArrowUp, Trash2 } from 'lucide-react';
import {
  Button,
  FormGrid,
  Input,
  Muted,
  Row,
  Select,
  Stack,
  Textarea,
  Toggle,
} from '../../../../../components/common';
import type {
  Condition,
  ConditionKind,
  ConditionOperator,
  LinkDocument,
  StatusConditionValue,
} from '../../../../../types/automation';

interface LinkPanelProps {
  fromName: string;
  toName: string;
  link: LinkDocument;
  position: number;
  total: number;
  approvalDeadlineHours: number | null;
  onChange: (patch: Partial<LinkDocument>) => void;
  onMove: (direction: -1 | 1) => void;
  onRemove: () => void;
}

const KIND_OPTIONS: { value: ConditionKind | ''; label: string }[] = [
  { value: '', label: 'Sempre (sem condição)' },
  { value: 'Status', label: 'Pelo status da etapa' },
  { value: 'Field', label: 'Por um campo do retorno' },
  { value: 'NaturalLanguage', label: 'Por uma pergunta ao Claude' },
  { value: 'Otherwise', label: 'Caso contrário' },
];

const STATUS_OPTIONS: { value: StatusConditionValue; label: string }[] = [
  { value: 'Success', label: 'Sucesso' },
  { value: 'Failure', label: 'Falha' },
  { value: 'NothingFound', label: 'Nada encontrado' },
];

const OPERATOR_OPTIONS: { value: ConditionOperator; label: string }[] = [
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

function defaultCondition(kind: ConditionKind): Condition {
  switch (kind) {
    case 'Status':
      return { kind, status: 'Success' };
    case 'Field':
      return { kind, field: '', operator: 'Equals', value: '' };
    case 'NaturalLanguage':
      return { kind, question: '' };
    default:
      return { kind };
  }
}

type TimingMode = 'none' | 'delay' | 'start';

export function LinkPanel({
  fromName,
  toName,
  link,
  position,
  total,
  approvalDeadlineHours,
  onChange,
  onMove,
  onRemove,
}: LinkPanelProps) {
  const condition = link.condition ?? null;
  const timingMode: TimingMode = link.timing?.delayMinutes
    ? 'delay'
    : link.timing?.startAt
      ? 'start'
      : 'none';
  const setCondition = (patch: Partial<Condition>) =>
    onChange({ condition: { ...(condition as Condition), ...patch } });

  function setTimingMode(mode: TimingMode) {
    if (mode === 'none') onChange({ timing: null });
    else if (mode === 'delay') onChange({ timing: { delayMinutes: 30, startAt: null } });
    else onChange({ timing: { delayMinutes: null, startAt: '02:00' } });
  }

  return (
    <Stack $gap={14}>
      <div>
        <strong>
          {fromName} → {toName}
        </strong>
        <br />
        <Muted>
          Saída {position + 1} de {total}. As condições são avaliadas na ordem e a primeira
          verdadeira é seguida (RN-S15).
        </Muted>
      </div>

      <Select
        label="Condição"
        value={condition?.kind ?? ''}
        onChange={(event) => {
          const kind = event.target.value as ConditionKind | '';
          onChange({ condition: kind ? defaultCondition(kind) : null });
        }}
        options={KIND_OPTIONS}
      />

      {condition?.kind === 'Status' && (
        <Select
          label="Seguir quando o status for"
          value={condition.status ?? 'Success'}
          onChange={(event) => setCondition({ status: event.target.value as StatusConditionValue })}
          options={STATUS_OPTIONS}
        />
      )}

      {condition?.kind === 'Field' && (
        <FormGrid $min={140}>
          <Input
            label="Campo do retorno"
            value={condition.field ?? ''}
            onChange={(event) => setCondition({ field: event.target.value })}
            placeholder="relevancia"
          />
          <Select
            label="Operador"
            value={condition.operator ?? 'Equals'}
            onChange={(event) =>
              setCondition({ operator: event.target.value as ConditionOperator })
            }
            options={OPERATOR_OPTIONS}
          />
          {condition.operator !== 'IsEmpty' && condition.operator !== 'IsNotEmpty' && (
            <Input
              label="Valor"
              value={condition.value ?? ''}
              onChange={(event) => setCondition({ value: event.target.value })}
            />
          )}
        </FormGrid>
      )}

      {condition?.kind === 'NaturalLanguage' && (
        <Textarea
          label="Pergunta"
          value={condition.question ?? ''}
          onChange={(event) => setCondition({ question: event.target.value })}
          hint="O Claude responde sim ou não com base no retorno da etapa."
        />
      )}

      {condition?.kind === 'Otherwise' && (
        <Muted>Seguida quando nenhuma outra condição das saídas for verdadeira.</Muted>
      )}

      <Select
        label="Quando começar a próxima etapa"
        value={timingMode}
        onChange={(event) => setTimingMode(event.target.value as TimingMode)}
        options={[
          { value: 'none', label: 'Imediatamente' },
          { value: 'delay', label: 'Depois de um atraso' },
          { value: 'start', label: 'Em um horário' },
        ]}
      />
      {timingMode === 'delay' && (
        <Input
          label="Esperar (minutos)"
          type="number"
          min={1}
          value={link.timing?.delayMinutes ?? ''}
          onChange={(event) =>
            onChange({
              timing: { delayMinutes: Number(event.target.value) || null, startAt: null },
            })
          }
        />
      )}
      {timingMode === 'start' && (
        <Input
          label="Começar às"
          type="time"
          value={link.timing?.startAt ?? ''}
          onChange={(event) =>
            onChange({ timing: { delayMinutes: null, startAt: event.target.value || null } })
          }
          hint="Se o horário já passou, a etapa começa imediatamente (RN-S07)."
        />
      )}

      <Row>
        <Toggle
          label="Exigir aprovação"
          checked={link.requiresApproval ?? false}
          onChange={(requiresApproval) => onChange({ requiresApproval })}
        />
        Exigir aprovação manual antes de seguir (RN-S08)
      </Row>
      {link.requiresApproval && (
        <Muted>
          A execução espera a sua decisão por{' '}
          {approvalDeadlineHours ? `${approvalDeadlineHours} h` : 'o prazo padrão da instância'}.
          Ajuste o prazo na aba Geral (RN-S09).
        </Muted>
      )}

      <Row $wrap>
        <Button size="sm" disabled={position === 0} onClick={() => onMove(-1)}>
          <ArrowUp size={13} /> Subir
        </Button>
        <Button size="sm" disabled={position === total - 1} onClick={() => onMove(1)}>
          <ArrowDown size={13} /> Descer
        </Button>
        <Button size="sm" variant="danger" onClick={onRemove}>
          <Trash2 size={13} /> Remover ligação
        </Button>
      </Row>
    </Stack>
  );
}
