import { EmptyState } from '../../components/common';

// Rotas ainda sem tela: cada tarefa do change troca este componente pela página real.
export function PlaceholderPage({ title }: { title: string }) {
  return <EmptyState title={title} description="Esta tela ainda não foi implementada." />;
}
