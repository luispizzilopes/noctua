---
tipo: adr
numero: 12
status: aceita
tags: [adr]
---
# ADR-12 — Etapa HTTP sem LLM e política de destino

> [!info] Status: aceita

## Contexto
Falar com um serviço externo exigia pedir ao Claude para rodar `curl` com a permissão "Executar comandos": gasta uso da assinatura, depende do modelo montar a chamada certa e deixa a requisição fora de qualquer contrato (segredo, retorno, nova tentativa). Como a URL e o body podem vir de marcadores alimentados por saída de LLM, o destino também precisa de política própria (SSRF).

## Decisão
- Novo tipo de ação **HTTP**, no molde da etapa de E-mail (RN-D14): `StepHttp` na definição da etapa, `SendHttpStep` como passo do `StepExecutionPipeline`, sem `IClaudeCodeRunner`.
- Peças reutilizáveis separadas do passo: `HttpRequestBuilder` (marcadores e segredos, com versão mascarada), `IHttpStepClient` (envio e leitura limitada), `IDestinationGuard` (destino permitido) e `HttpFailureClassifier` (temporária, definitiva ou configuração). Polling e callback as reaproveitam.
- O destino é decidido **na conexão**: o `SocketsHttpHandler` consulta o `IDestinationGuard` para cada endereço resolvido, fechando a janela de DNS rebinding e cobrindo redirects. Validar só a URL foi descartado.
- A **allowlist de hosts é da instância**, não da automação: o destino é uma decisão de segurança de quem roda a instância, e uma automação importada não a amplia.
- POST e PATCH não repetem por padrão; com repetição ligada, `Idempotency-Key` estável entre as tentativas (derivada da execução, da etapa e do item, porque cada tentativa abre uma passagem nova da etapa).
- O **assistente de automações cria e edita** etapas HTTP (RN-I13), vendo só nomes de segredos e de hosts liberados. O `ProposalGuard` recusa segredo inexistente e credencial escrita; o resumo de revisão mostra a requisição inteira antes de criar, e a proposta sempre entra como rascunho. Antes ele não criava; mudou a pedido, mantendo as proteções acima.
- O corpo da resposta só entra no retorno guardado se a etapa liga `StoreBody` ou se uma etapa seguinte o referencia.
- O formato de exportação passa à **versão 3** (`definition.steps[].http`, [[ADR-09 Formato de exportação e importação]]); instâncias antigas recusam o arquivo com a mensagem de versão.
- O corpo bruto da resposta não é guardado por padrão.

## Consequências
- Chamadas determinísticas, baratas e verificáveis; segredos só em memória no envio.
- Chamar `localhost` é legítimo, mas exige liberar o host na instância (atrito aceito; a mensagem de erro aponta onde).
- Fora de escopo: multipart, OAuth, WebSocket/SSE, mTLS, proxy e cookies persistentes.

Relacionado: [[Etapas HTTP]] (RN-H01 a RN-H15), [[Permissões e segurança]] (RN-P10).
