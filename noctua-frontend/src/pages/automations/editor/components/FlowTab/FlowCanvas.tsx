import '@xyflow/react/dist/style.css';
import {
  Background,
  Controls,
  ReactFlow,
  ReactFlowProvider,
  useNodesState,
  useReactFlow,
  type Connection,
} from '@xyflow/react';
import { useCallback, useEffect } from 'react';
import { LinkEdge, type LinkFlowEdge } from '../LinkEdge/LinkEdge';
import { StepNode, type StepFlowNode } from '../StepNode/StepNode';
import { separateFromOthers, type Position } from '../../../../../utils/flowGraph';
import { Canvas } from './FlowTab.styles';

const nodeTypes = { step: StepNode };

// Tamanho usado até o React Flow medir o card (a largura é a do CSS do card).
const DEFAULT_CARD = { width: 230, height: 120 };
const edgeTypes = { link: LinkEdge };

interface FlowCanvasProps {
  nodes: StepFlowNode[];
  edges: LinkFlowEdge[];
  fitVersion: number;
  onSelectStep: (key: string) => void;
  onSelectLink: (from: string, to: string) => void;
  onClearSelection: () => void;
  onConnect: (from: string, to: string) => void;
  /** Chamado uma vez, ao soltar o nó: durante o arrasto o diagrama anda sozinho, sem re-renderizar a aba. */
  onMove: (key: string, position: Position) => void;
  onMoveEnd: () => void;
}

function Inner({
  nodes: propNodes,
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

  // Durante o arrasto os nós vivem só aqui: gravar cada pixel no estado da aba re-renderizava o painel lateral inteiro a cada
  // movimento do mouse (a tela piscava). O que vem de fora (seleção, edição, posição gravada) sobrescreve esta cópia.
  const [nodes, setNodes, onNodesChange] = useNodesState(propNodes);
  useEffect(() => setNodes(propNodes), [propNodes, setNodes]);

  useEffect(() => {
    // Espera o React Flow medir os nós antes de enquadrar.
    const id = window.setTimeout(() => fitView({ padding: 0.2, maxZoom: 1 }), 50);
    return () => window.clearTimeout(id);
  }, [fitVersion, fitView]);

  const handleNodeDragStop = useCallback(
    (_: unknown, node: StepFlowNode) => {
      // Um card não pode ficar em cima de outro: ao soltar, vai para o vão livre mais próximo. Encostado é permitido.
      const size = (item: StepFlowNode) => ({
        width: item.measured?.width ?? DEFAULT_CARD.width,
        height: item.measured?.height ?? DEFAULT_CARD.height,
      });
      const others = nodes
        .filter((other) => other.id !== node.id)
        .map((other) => ({ ...other.position, ...size(other) }));
      const position = separateFromOthers({ ...node.position, ...size(node) }, others);

      if (position.x !== node.position.x || position.y !== node.position.y)
        setNodes((current) =>
          current.map((item) => (item.id === node.id ? { ...item, position } : item)),
        );
      onMove(node.id, position);
      onMoveEnd();
    },
    [nodes, setNodes, onMove, onMoveEnd],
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
      onNodesChange={onNodesChange}
      onNodeDragStop={handleNodeDragStop}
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
