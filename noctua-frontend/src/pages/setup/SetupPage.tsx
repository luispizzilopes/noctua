import { useState, type FormEvent } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { Button, FormError, Input, Loading, OwlMark } from '../../components/common';
import { useSetup } from '../../hooks/useSetup';
import { getToken } from '../../services/api/api';
import { Card, Form, Hero, Screen, TokenBox } from './SetupPage.styles';

export function SetupPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const { configured, loading, working, error, configure, connect, reload } = useSetup();
  const [token, setToken] = useState('');
  const [createdToken, setCreatedToken] = useState<string | null>(null);
  const expired = Boolean((location.state as { expired?: boolean } | null)?.expired);

  // Token já guardado e sem token novo para mostrar: não há o que configurar.
  if (getToken() && !createdToken) return <Navigate to="/" replace />;
  if (loading) return <Loading fill />;

  async function handleConfigure() {
    const created = await configure();
    if (created) setCreatedToken(created);
  }

  async function handleConnect(event: FormEvent) {
    event.preventDefault();
    if (await connect(token)) navigate('/', { replace: true });
  }

  return (
    <Screen>
      <Card>
        <Hero>
          <OwlMark size={56} />
        </Hero>
        {createdToken ? (
          <>
            <h1>Tudo pronto</h1>
            <p>
              Este é o seu token de acesso. Ele só aparece agora; o Noctua guarda apenas o hash. Já
              o guardamos neste navegador. Copie para usar em outro.
            </p>
            <TokenBox>{createdToken}</TokenBox>
            <Button variant="primary" onClick={() => navigate('/', { replace: true })}>
              Entrar no Noctua
            </Button>
          </>
        ) : configured === false ? (
          <>
            <h1>Primeiro acesso</h1>
            <p>
              Esta instância ainda não foi configurada. Vamos gerar o token que protege o acesso
              local. O Noctua nunca pede nem guarda as credenciais da sua conta Claude.
            </p>
            <FormError message={error} />
            <Button variant="primary" loading={working} onClick={handleConfigure}>
              Configurar instância
            </Button>
          </>
        ) : configured === true ? (
          <Form onSubmit={handleConnect}>
            <h1>Acesso ao Noctua</h1>
            {expired && <FormError message="O token não é mais válido. Informe o token atual." />}
            <p>
              Informe o token de acesso desta instância. Perdeu? No terminal, rode{' '}
              <code>ExtendFile.Noctua.Presentation --reset-token</code>.
            </p>
            <Input
              label="Token"
              type="password"
              autoComplete="off"
              placeholder="nct_…"
              value={token}
              onChange={(event) => setToken(event.target.value)}
            />
            <FormError message={error} />
            <Button type="submit" variant="primary" loading={working} disabled={!token.trim()}>
              Entrar
            </Button>
          </Form>
        ) : (
          <>
            <h1>Instância indisponível</h1>
            <FormError message={error} />
            <Button onClick={reload}>Tentar de novo</Button>
          </>
        )}
      </Card>
    </Screen>
  );
}
