import '@xyflow/react/dist/style.css';
import {
  Background,
  Controls,
  ReactFlow,
  ReactFlowProvider,
  useReactFlow,
  type Connection,
  type OnNodesChange,
} from '@xyflow/react';
import { useCallback, useEffect } from 'react';
import { LinkEdge, type LinkFlowEdge } from '../LinkEdge/LinkEdge';
import { StepNode, type StepFlowNode } from '../StepNode/StepNode';
import type { Position } from '../../../../../utils/flowGraph';
import { Canvas } from './FlowTab.styles';

const nodeTypes = { step: StepNode };
const edgeTypes = { link: LinkEdge };

interface FlowCanvasProps {
  nodes: StepFlowNode[];
  edges: LinkFlowEdge[];
  fitVersion: number;
  onSelectStep: (key: string) => void;
  onSelectLink: (from: string, to: string) => void;
  onClearSelection: () => void;
  onConnect: (from: string, to: string) => void;
  onMove: (key: string, position: Position) => void;
  onMoveEnd: () => void;
}

function Inner({
  nodes,
  edges,
  fitVersion,
  onSelectStep,
  onSelectLink,
  onClearSelection,
  onConnect,
  onMove,
  onMoveEnd,
}: FlowCanvasProps) {
  const { fitView } = useReactFlow();

  useEffect(() => {
    // Espera o React Flow medir os nós antes de enquadrar.
    const id = window.setTimeout(() => fitView({ padding: 0.2, maxZoom: 1 }), 50);
    return () => window.clearTimeout(id);
  }, [fitVersion, fitView]);

  const handleNodesChange: OnNodesChange<StepFlowNode> = useCallback(
    (changes) => {
      for (const change of changes.getByType('position')) {
        if (change.position) onMove(change.id, change.position);
      }
    },
    [onMove],
  );

  const handleConnect = useCallback(
    (connection: Connection) => {
      if (connection.source && connection.target) onConnect(connection.source, connection.target);
    },
    [onConnect],
  );

  return (
    <ReactFlow
      nodes={nodes}
      edges={edges}
      nodeTypes={nodeTypes}
      edgeTypes={edgeTypes}
      onNodesChange={handleNodesChange}
      onNodeDragStop={onMoveEnd}
      onConnect={handleConnect}
      onNodeClick={(_, node) => onSelectStep(node.id)}
      onEdgeClick={(_, edge) => onSelectLink(edge.source, edge.target)}
      onPaneClick={onClearSelection}
      deleteKeyCode={null}
      fitView
      minZoom={0.3}
      proOptions={{ hideAttribution: true }}
    >
      <Background />
      <Controls showInteractive={false} />
    </ReactFlow>
  );
}

export function FlowCanvas(props: FlowCanvasProps) {
  return (
    <Canvas>
      <ReactFlowProvider>
        <Inner {...props} />
      </ReactFlowProvider>
    </Canvas>
  );
}
