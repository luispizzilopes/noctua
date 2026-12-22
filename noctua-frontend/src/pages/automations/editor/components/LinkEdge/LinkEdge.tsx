import {
  BaseEdge,
  EdgeLabelRenderer,
  getBezierPath,
  useNodes,
  type Edge,
  type EdgeProps,
} from '@xyflow/react';
import { Clock, Hand } from 'lucide-react';
import type { LinkDocument } from '../../../../../types/automation';
import { describeCondition } from '../../../../../utils/flowGraph';
import {
  polylineMidpoint,
  polylinePath,
  routeLink,
  type Rect,
} from '../../../../../utils/flowRouting';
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
  const nodes = useNodes();
  const obstacles: Rect[] = nodes.map((node) => ({
    x: node.position.x,
    y: node.position.y,
    width: node.measured?.width ?? 230,
    height: node.measured?.height ?? 120,
  }));
  const route = routeLink({ x: sourceX, y: sourceY }, { x: targetX, y: targetY }, obstacles);
  const [bezier, bezierX, bezierY] = getBezierPath({
    sourceX,
    sourceY,
    sourcePosition,
    targetX,
    targetY,
    targetPosition,
  });
  const path = route.kind === 'polyline' ? polylinePath(route.points) : bezier;
  const middle = route.kind === 'polyline' ? polylineMidpoint(route.points) : null;
  const labelX = middle?.x ?? bezierX;
  const labelY = middle?.y ?? bezierY;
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
