import { Handle, Position, type Node, type NodeProps } from '@xyflow/react';
import { Chip } from '../../../../../components/common';
import { actionTypes } from '../../../../../data/actionTypes';
import type { StepDocument } from '../../../../../types/automation';
import { Key, Meta, Node as NodeBox, Title } from './StepNode.styles';

export interface StepNodeData extends Record<string, unknown> {
  step: StepDocument;
  isStart: boolean;
  unreachable: boolean;
}

export type StepFlowNode = Node<StepNodeData, 'step'>;

export function StepNode({ data, selected }: NodeProps<StepFlowNode>) {
  const { step, isStart, unreachable } = data;
  const type = actionTypes[step.actionType];
  const Icon = type.icon;

  return (
    <NodeBox $selected={Boolean(selected)} $invalid={unreachable}>
      <Handle type="target" position={Position.Left} />
      <Title>
        <Icon size={15} aria-hidden="true" />
        <span>{step.name || 'Sem nome'}</span>
      </Title>
      <Key>{step.key}</Key>
      <Meta>
        {isStart && <Chip tone="accent">Início</Chip>}
        <Chip tone="info">{type.label}</Chip>
        {step.repeat && <Chip tone="violet">Repete por item</Chip>}
        {step.optional && <Chip>Opcional</Chip>}
        {step.unrestricted && <Chip tone="err">Sem restrições</Chip>}
        {unreachable && <Chip tone="err">Inalcançável</Chip>}
      </Meta>
      <Handle type="source" position={Position.Right} />
    </NodeBox>
  );
}
