import { Link } from 'react-router-dom';
import { EmptyState } from '../../components/common';

export function NotFoundPage() {
  return (
    <EmptyState
      title="Página não encontrada"
      description="O endereço não existe no Noctua."
      action={<Link to="/">Voltar ao Painel</Link>}
    />
  );
}
