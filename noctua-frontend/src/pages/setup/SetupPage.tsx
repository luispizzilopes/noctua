import { useCallback, useEffect, useRef } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { Button, FormError, Loading, OwlMark } from '../../components/common';
import { useSetup } from '../../hooks/useSetup';
import { getToken } from '../../services/api/api';
import { Card, Hero, Screen } from './SetupPage.styles';

// Não há o que digitar: a tela só pede o token à instância local e entra. Aparece quando o navegador não tem token
// ou o dele foi recusado (RN-P09).
export function SetupPage() {
  const navigate = useNavigate();
  const { working, error, start } = useSetup();
  const started = useRef(false);

  const enter = useCallback(async () => {
    if (await start()) navigate('/', { replace: true });
  }, [start, navigate]);

  useEffect(() => {
    if (started.current || getToken()) return;
    started.current = true;
    enter();
  }, [enter]);

  if (getToken()) return <Navigate to="/" replace />;
  if (working) return <Loading fill />;

  return (
    <Screen>
      <Card>
        <Hero>
          <OwlMark size={56} />
        </Hero>
        <h1>Instância indisponível</h1>
        <FormError message={error} />
        <Button variant="primary" onClick={enter}>
          Tentar de novo
        </Button>
      </Card>
    </Screen>
  );
}
