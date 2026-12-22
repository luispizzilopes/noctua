## 1. Regras e decisões

- [ ] 1.1 Acrescentar RN-H29 a RN-H44 em `docs/02 - Regras de negócio/Etapas HTTP.md`; verificar que cada ID citado em `specs/` existe
- [ ] 1.2 Atualizar `Segurança da Instância Local.md` (exceção de rota, `Host` público só no callback, nota sobre `X-Forwarded-For`), `Fora de escopo.md`, `Execuções e retorno.md` e `Notificações.md`; verificar os links
- [ ] 1.3 Registrar o ADR "Callback de uso único com rota pública mínima" e a linha no `Registro de decisões`; verificar o `MOC Decisões`

## 2. Domínio

- [ ] 2.1 `ActionType.HttpCallback` e value object `StepCallback` (requisição, prazo, ação ao vencer, prorrogações, condição de falha, validação do remetente); verificar construção válida e inválida (prazo acima de 30 dias, prorrogações fora de 0–10)
- [ ] 2.2 Entidade `CallbackWait` com estados `Pending`, `Consumed`, `Expired`, `Cancelled` e transições (consumir, expirar, cancelar, prorrogar); verificar por tabela, incluindo prorrogar espera concluída
- [ ] 2.3 Derivação do token (`HMAC(callbackKey, stepRunId)`), hash e comparação; verificar que o mesmo `StepRunId` gera o mesmo token e outro gera diferente
- [ ] 2.4 `CallbackSignatureVerifier` (segredo compartilhado e HMAC-SHA256 hexadecimal com prefixo opcional, tempo constante); verificar com assinatura válida, inválida, ausente e prefixo
- [ ] 2.5 Validação ao salvar e ativar (marcador do callback só na própria etapa, aviso sem marcador, prazo, condição sem linguagem natural, segredo existente); verificar rascunho incompleto e referência indevida
- [ ] 2.6 Incluir `ActionType.HttpCallback` nos efeitos externos e no `ActionTypeCatalog`; verificar a recusa de "seguir automaticamente"

## 3. Aplicação

- [ ] 3.1 `AwaitCallbackStep` fase de envio (cria a `CallbackWait` antes do envio, requisição inicial, critério de aceita, desfecho `Esperar`); verificar que a recusa da inicial cancela a espera e não deixa token válido
- [ ] 3.2 `AwaitCallbackStep` fase de retomada (lê o payload, condição de falha, schema tipado, retorno `corpo`/`cabecalhos`/`query`/`recebido_em`); verificar sucesso, falha por condição e retorno inválido
- [ ] 3.3 `ReceiveCallbackCommand` com consumo atômico (`UPDATE ... WHERE Pending`) e retomada do `Run` no mesmo commit; verificar com duas chamadas simultâneas (só uma vence) e callback antes da inicial aceita
- [ ] 3.4 Validação do remetente antes do consumo (rejeição sem queimar o token); verificar token ainda válido depois de assinatura inválida
- [ ] 3.5 Expiração (expirar ou seguir com `sem_resposta`), aviso de 1 h e prorrogação (`ExpireCallbackCommand`, `WarnCallbackCommand`, `ExtendCallbackCommand`); verificar prorrogação com prazo vencido e o limite de prorrogações
- [ ] 3.6 Cancelar e pular invalidam o token; pausa mantém a espera; verificar o callback posterior ao cancelamento
- [ ] 3.7 Reexecução a partir da etapa gera nova requisição e novo token com aviso na confirmação; espera pendente continua com o mesmo token; verificar os dois caminhos
- [ ] 3.8 Callback manual (`callback/simulate`) com Bearer, registrado com o usuário e consumindo o token; verificar 409 sem espera
- [ ] 3.9 Dados recebidos: campos declarados, resumo mascarado, headers sensíveis e segredos mascarados, armazenamento opcional do corpo; verificar com `Authorization` recebido
- [ ] 3.10 Repetição por item com espera e token próprios, em sequência; verificar 2 itens e falha parcial
- [ ] 3.11 Notificações de aviso e vencimento e eventos em tempo real; verificar a central e o hub
- [ ] 3.12 Exportação e importação da definição sem tokens, hashes nem URL pública; verificar round-trip e importação sem segredo do remetente
- [ ] 3.13 Resumo de efeitos com método, host, prazo e estado da URL pública; verificar com aprovação pendente

## 4. Presentation e segurança

- [ ] 4.1 `CallbackController` anônimo (`POST`/`PUT`, resposta `202` e rejeição genérica idêntica em status, corpo e cabeçalhos), sem CORS e com limite de corpo; verificar token inexistente versus consumido com resposta idêntica
- [ ] 4.2 Atributo `PublicCallbackEndpoint` e ajuste do `HostGuardMiddleware` (host público só nessa rota) e da autenticação Bearer; verificar `Host` público em outra rota recusado e demais rotas ainda exigindo Bearer
- [ ] 4.3 Rate limit por token (10/min) e por origem (60/min), sem confiar em `X-Forwarded-For`; verificar a 11ª chamada com 429
- [ ] 4.4 Teste de arquitetura que lista as rotas anônimas e falha com qualquer rota além de configuração inicial, sessão e callback; verificar que passa hoje e falha ao adicionar uma rota anônima de teste
- [ ] 4.5 Log, trace e erro sem o token (`/api/v1/callbacks/••••`) e registro do token no `ISecretMasker`; verificar varrendo os logs de um fluxo completo
- [ ] 4.6 Chamada `OPTIONS` e métodos fora de `POST`/`PUT` sem cabeçalhos CORS; verificar a resposta

## 5. Infraestrutura e persistência

- [ ] 5.1 Chave `callbackKey` em `keys/` criada sob demanda, com o mesmo cuidado dos segredos; verificar que copiar só o banco não reproduz tokens
- [ ] 5.2 Migration `AddHttpCallbackStep` (tabela `CallbackWait`, índices, colunas da etapa, `PublicBaseUrl` e limites); verificar em SQLite real com dados antigos e novos
- [ ] 5.3 `CallbackExpiryJob` (tick de 30 s, só envia commands); verificar vencimento em até 30 s e recuperação ao iniciar com espera vencida
- [ ] 5.4 Retenção do corpo recebido junto com os logs; verificar execução de 91 dias
- [ ] 5.5 Endpoints de configuração da URL pública e dos limites com validação de formato e de faixas; verificar 400 para caminho na URL e corpo de 50 MB

## 6. Frontend

- [ ] 6.1 Tipo HTTP com callback no editor de fluxo, reutilizando o editor de requisição; verificar a criação de uma etapa completa
- [ ] 6.2 Campos de prazo, ação ao vencer, prorrogações, remetente (segredo por nome), condição de falha, endereço de exemplo com botão copiar e avisos (sem marcador, sem URL pública); verificar os avisos
- [ ] 6.3 URL pública base em Configurações, com ajuda sobre túnel e exemplo de endereço; verificar o erro de formato com `extractApiError`
- [ ] 6.4 Tela da execução: motivo "chamada", prazo restante, "Prorrogar", token mascarado, "Enviar callback manual" e atualização ao vivo; verificar a chegada do callback sem recarregar
- [ ] 6.5 Aviso de prazo total em repetição por item; verificar na tela

## 7. Ponta a ponta

- [ ] 7.1 Teste com SQLite real, CLI falso e servidor HTTP local: a etapa envia a requisição com `{callback.url}`, o servidor chama de volta, o corpo vira o retorno e a etapa seguinte o usa; verificar que o Claude real e a internet nunca são chamados
- [ ] 7.2 Testes de segurança: token reutilizado, inválido e de outra espera com resposta idêntica; callbacks concorrentes; HMAC válido e inválido; corpo grande; rate limit; `Host` público em outra rota; demais rotas sem Bearer
- [ ] 7.3 Testes de ciclo de vida: expiração (expirar e seguir), reinício com espera pendente sem reenviar a inicial, falha da inicial sem espera pendente, cancelamento e callback manual
- [ ] 7.4 Rodar `openspec validate add-http-callback-step` e as suítes do backend e do frontend; verificar que tudo passa
