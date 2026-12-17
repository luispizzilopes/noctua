import {
  BaseEdge,
  EdgeLabelRenderer,
  getBezierPath,
  type Edge,
  type EdgeProps,
} from '@xyflow/react';
import { Clock, Hand } from 'lucide-react';
import type { LinkDocument } from '../../../../../types/automation';
import { describeCondition } from '../../../../../utils/flowGraph';
import { Label } from './LinkEdge.styles';

export interface LinkEdgeData extends Record<string, unknown> {
  link: LinkDocument;
}

export type LinkFlowEdge = Edge<LinkEdgeData, 'link'>;

function timingLabel(link: LinkDocument): string {
  if (link.timing?.delayMinutes) return `esperar ${link.timing.delayMinutes} min`;
  if (link.timing?.startAt) return `às ${link.timing.startAt}`;
  return '';
}

export function LinkEdge({
  id,
  sourceX,
  sourceY,
  targetX,
  targetY,
  sourcePosition,
  targetPosition,
  data,
  selected,
}: EdgeProps<LinkFlowEdge>) {
  const [path, labelX, labelY] = getBezierPath({
    sourceX,
    sourceY,
    sourcePosition,
    targetX,
    targetY,
    targetPosition,
  });
  const link = data?.link;
  const condition = describeCondition(link?.condition);
  const timing = link ? timingLabel(link) : '';
  const showLabel = Boolean(condition || timing || link?.requiresApproval);

  return (
    <>
      <BaseEdge
        id={id}
        path={path}
        style={{
          stroke: selected ? 'var(--accent)' : 'var(--dim)',
          strokeWidth: selected ? 2.5 : 1.5,
        }}
      />
      {showLabel && (
        <EdgeLabelRenderer>
          <Label
            $selected={Boolean(selected)}
            style={{ transform: `translate(-50%, -50%) translate(${labelX}px, ${labelY}px)` }}
          >
            {condition && <span>{condition}</span>}
            {timing && (
              <span>
                <Clock size={11} aria-hidden="true" /> {timing}
              </span>
            )}
            {link?.requiresApproval && (
              <span>
                <Hand size={11} aria-hidden="true" /> aprovação
              </span>
            )}
          </Label>
        </EdgeLabelRenderer>
      )}
    </>
  );
}
