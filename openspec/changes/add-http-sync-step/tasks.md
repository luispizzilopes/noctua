## 1. Regras e decisões

- [x] 1.1 Criar `docs/02 - Regras de negócio/Etapas HTTP.md` com RN-H01 a RN-H15 e linkar no `docs/00 - Início.md`; verificar que cada ID citado em `specs/` existe no documento
- [x] 1.2 Atualizar a tabela de tipos de ação em `Etapas e cascata.md` e registrar o tipo HTTP em `Execuções e retorno.md`; verificar os links entre os documentos
- [x] 1.3 Registrar o ADR "Etapa HTTP sem LLM e política de destino" e a linha no `Registro de decisões`; verificar o link no `MOC Decisões`

## 2. Domínio

- [x] 2.1 `ActionType.Http`, value object `StepHttp` (método, URL, headers, query, body, status aceitos, timeout, `VerifyTls`, `StoreBody`, `RetryNonIdempotent`) e extensão de `StepSpec`/`Step`; verificar com testes de construção válida e inválida
- [x] 2.2 `HttpFailureClassifier` (status e exceção para temporária, definitiva ou configuração, com cálculo de espera por `Retry-After`); verificar com teste por tabela cobrindo 2xx, 4xx, 429, 5xx, timeout e rede
- [x] 2.3 Contrato `IDestinationGuard` e regras de endereço (loopback, privados, link-local, CGNAT, IPv4 mapeado em IPv6) com a allowlist por host e porta; verificar com testes por tabela de endereços
- [x] 2.4 Entrada de `ActionType.Http` no `ActionTypeCatalog` (sem permissões, sem modelo, retorno `status`/`corpo`) e no conjunto de tipos com efeito externo de `ApprovalPolicy`; verificar que "seguir automaticamente" é recusado ao salvar e ao ativar
- [x] 2.5 Validação estrutural e de ativação da etapa HTTP em `Automation.Authoring` e `Automation.Activation` (RN-A05), incluindo automação só com etapas HTTP ativável sem Claude Code; verificar com testes de rascunho incompleto e de ativação

## 3. Aplicação

- [x] 3.1 `HttpRequestBuilder` com resolução de marcadores, segredos e versão mascarada para exibição; verificar com teste de marcador inexistente, segredo inexistente e segredo em URL, header e body
- [x] 3.2 Interface `IHttpStepClient`, `HttpResponseSnapshot` e erros classificados; verificar com dublê em teste unitário do passo
- [x] 3.3 `SendHttpStep` no pipeline (primeiro passo para o tipo HTTP, `null` para os demais), com critério de sucesso, retorno `status`/`cabecalhos`/`corpo`/`duracao_ms`, resumo mascarado e armazenamento opcional do corpo; verificar com `StepPipelineUnitTests` para sucesso, status recusado e corpo não JSON
- [x] 3.4 Nova tentativa: POST/PATCH sem repetição por padrão, `Idempotency-Key` estável por `StepRunId` e teto para `Retry-After`; verificar com testes de 503→200 em GET, POST sem repetição e POST com chave
- [x] 3.5 Validação dos campos de retorno declarados contra o schema tipado com caminho do erro; verificar com campo ausente e tipo errado (integração com `add-typed-step-outputs`)
- [x] 3.6 Mascaramento de URL, headers sensíveis, corpo e mensagens de erro nos logs e no histórico; verificar com servidor que ecoa o segredo e header `X-Api-Key` digitado
- [x] 3.7 Comando e controller da prévia (`POST /api/v1/http-steps/preview`) com confirmação fora de GET; verificar que não cria execução e que respeita guard e limites
- [x] 3.8 Resumo de efeitos da aprovação com método, host e aviso de TLS desligado; verificar com aprovação pendente de etapa HTTP
- [x] 3.9 Exportação e importação da definição HTTP (sem valores de segredo), com aviso de segredo ausente e de host fora da allowlist; verificar com round-trip e importação em instância sem o segredo
- [x] 3.10 Assistente de automações: decidir e registrar se cria etapas HTTP; se criar, receber só nomes de segredos e validar host e segredo no `ProposalGuard`; verificar com proposta com segredo inexistente

## 4. Infraestrutura e persistência

- [x] 4.1 `HttpStepClient` sobre `SocketsHttpHandler` com `ConnectCallback` que consulta o `IDestinationGuard` por endereço resolvido, limite de 5 redirects, leitura limitada a 5 MB e TLS configurável; verificar contra servidor local de teste (sucesso, redirect, timeout, resposta grande)
- [x] 4.2 Implementação do `IDestinationGuard` com a allowlist das configurações da instância; verificar SSRF: loopback, `::ffff:127.0.0.1`, redirect para IP privado e DNS que resolve para IP privado
- [x] 4.3 Migration `AddHttpStepToSteps` (coluna `Http` e allowlist nas configurações); verificar em SQLite real com automações antigas e novas na mesma base
- [x] 4.4 Endpoints de leitura e escrita da allowlist em `instance-settings` (400 para entrada com esquema ou caminho); verificar com teste de API e que só o token local acessa

## 5. Frontend

- [x] 5.1 Tipo HTTP no editor de fluxo, ocultando modelo, espaço e permissões; verificar na tela que o painel muda ao escolher o tipo
- [x] 5.2 Editor de requisição (método, URL, abas Headers/Params/Body, critério de sucesso, limites, nova tentativa, TLS, armazenar corpo, campos de retorno); verificar criação de uma requisição POST com JSON
- [x] 5.3 Seletor de segredos por nome que insere `{segredos.NOME}`; verificar que nenhum valor aparece na interface
- [x] 5.4 Botão "Testar requisição" com confirmação fora de GET e exibição mascarada de request e response; verificar com destino permitido e bloqueado
- [x] 5.5 Avisos de TLS desligado e de host fora da allowlist, e tela da allowlist em Configurações; verificar adicionar e remover host
- [x] 5.6 Erros de API da etapa HTTP com `extractApiError` ligados ao campo; verificar referência a campo inexistente

## 6. Ponta a ponta

- [x] 6.1 Teste de integração com SQLite real, CLI falso e servidor HTTP local em porta efêmera: etapa HTTP cria um recurso, a etapa seguinte usa `{etapas.criar.corpo.id}`, condição de ramificação por `status`; verificar que o Claude real e a internet nunca são chamados
- [x] 6.2 Teste ponta a ponta de repetição por item com etapa HTTP por item e uma falha parcial (RN-S20); verificar o estado "Concluída com falhas"
- [x] 6.3 Teste de automação só com etapas HTTP ativada sem Claude Code pronto; verificar a ativação e a execução
- [x] 6.4 Rodar `openspec validate add-http-sync-step` e a suíte completa do backend e do frontend; verificar que tudo passa
