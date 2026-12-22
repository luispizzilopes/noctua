---
tipo: adr
numero: 14
status: aceita
tags: [adr]
---
# ADR-14 — Callback de uso único com rota pública mínima

> [!info] Status: aceita

## Contexto
Serviços como CI, geração de relatório e pagamento avisam o fim chamando uma URL de volta, sem endpoint de consulta. A instância escuta só em `127.0.0.1`, exige Bearer e valida o `Host` (RN-P09); um serviço externo não a alcança, e abrir a instância inteira seria inaceitável.

## Decisão
- Novo `ActionType.HttpCallback` com o passo `AwaitCallbackStep`, em duas passagens pela fila: **envio** (cria a espera, envia a inicial, confere "aceita") e **recebido** (lê o conteúdo e conclui). Entre elas, Aguardando com `WaitReason = Callback`, sem vaga (ADR-13).
- **Token derivado**: `HMAC-SHA256(callbackKey, stepRunId)` com a chave em `keys/`; no banco só `SHA-256(token)`. A derivação permite que as novas tentativas da inicial reenviem o mesmo token sem guardá-lo; etapa refeita tem outro `StepRunId`. Descartados: token aleatório por tentativa (esperas órfãs) e token cifrado em disco.
- **Consumo atômico** no banco (`UPDATE ... WHERE Status = Pending AND ExpiresAt > agora`); só quem altera 1 linha retoma a execução, no mesmo commit. Sem lock em memória.
- **Rota mínima** `POST|PUT /api/v1/callbacks/{token}`, marcada por `PublicCallbackEndpoint`, resposta genérica idêntica para qualquer rejeição, sem CORS, com limite de corpo e rate limit por token e por origem; `X-Forwarded-For` não é confiado. Teste de arquitetura das rotas anônimas.
- **`HostGuard` com escopo**: o host da URL pública base vale só na rota de callback.
- **Validação do remetente antes do consumo** (segredo compartilhado ou HMAC do corpo): falha não queima o token.
- Callback antes da inicial aceita: a espera existe antes do envio, o conteúdo fica guardado e só retoma a execução depois da aceita.
- `CallbackExpiryJob` (tick de 30 s) só envia commands de vencer e avisar; prorrogação manual.
- Webhook como gatilho e túnel embutido continuam fora de escopo.

## Consequências
- Superfície nova de entrada, contida em uma rota, um atributo e um teste que falha com qualquer outra rota anônima.
- Perder `keys/` deixa as esperas pendentes inalcançáveis; elas expiram (mesmo trade-off dos segredos).
- O limite por origem é grosseiro atrás de túnel; o por token protege a espera.

Relacionado: [[Etapas HTTP]] (RN-H29 a RN-H44), [[Segurança da Instância Local]], [[ADR-12 Etapa HTTP sem LLM e política de destino]], [[ADR-13 Polling como espera agendada pela fila]].
