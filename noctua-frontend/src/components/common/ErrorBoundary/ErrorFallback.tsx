import { useRouteError } from 'react-router-dom';
import { Button } from '../Button/Button';
import { EmptyState } from '../EmptyState/EmptyState';

export function ErrorFallback({ onRetry }: { onRetry?: () => void }) {
  return (
    <EmptyState
      title="Algo deu errado nesta tela"
      description="O restante do Noctua continua funcionando. Tente de novo ou volte ao Painel."
      action={
        <Button onClick={onRetry ?? (() => window.location.assign('/'))}>Tentar de novo</Button>
      }
    />
  );
}

// Usado como errorElement das rotas: mantém o menu e mostra o erro só na área de conteúdo.
export function RouteErrorFallback() {
  useRouteError();
  return <ErrorFallback onRetry={() => window.location.reload()} />;
}
