/opsx:propose add-http-sync-step

## Contexto
Hoje toda etapa do Noctua chama o Claude Code, com uma exceção: o tipo de ação **E-mail** (RN-D14 a RN-D21), que roda sem LLM, sem perfil de modelo, sem workspace e sem permissões. Quero um novo tipo de ação nesse molde, **HTTP síncrono**: a etapa envia uma requisição HTTP, espera a resposta e segue com ela como retorno.

Esta é a **primeira de três changes** (`add-http-sync-step`, `add-http-polling-step`, `add-http-callback-step`). Ela cria a **base compartilhada** que as outras duas reutilizam: modelo de requisição, segredos, proteção contra SSRF, critério de sucesso, retorno tipado e UI de edição. Projete essa base já pensando nos dois usos seguintes, **sem implementar polling nem callback aqui**.

Leia antes de propor: `docs/02 - Regras de negócio/Etapas e cascata.md`, `E-mail.md`, `Execuções e retorno.md`, `Permissões e segurança.md`, `Limites e concorrência.md`, `docs/06 - Arquitetura/Motor de Execução.md`, `Segurança da Instância Local.md`, `docs/04 - Decisões/Fora de escopo.md`, ADR-06 e ADR-09. No código: `Step.cs`/`StepSpec`, `ActionType`, `StepExecutionPipeline`, `StepResultContract` e a implementação da etapa de E-mail. Veja a change em andamento `add-typed-step-outputs` (campos de retorno tipados) para não conflitar.

## Requisitos
**Requisição**
- Método (GET, POST, PUT, PATCH, DELETE), URL, **headers** (lista chave/valor), **query params** e **body** (JSON, texto, `application/x-www-form-urlencoded`; multipart fora de escopo).
- URL, headers, params e body aceitam os marcadores de qualquer instrução (RN-S02): `{variavel}`, `{item}`, `{etapas.chave.campo}`, `{execucao.data|hora}`. Marcador inexistente é erro de configuração.
- **Segredos**: `{segredos.NOME}` permitido em headers, query e body, resolvido só na hora do envio. Vale RN-P10: o valor nunca aparece em log, resultado, tarefa nem resposta da API, e respostas e erros também passam pelo mascaramento.
- Padrões propostos (ajustáveis nas configurações da instância): timeout 30 s (máximo 5 min), até 5 redirects, resposta lida até 5 MB (acima disso a etapa falha com "resposta grande demais"), validação de certificado TLS ligada, com opção explícita e avisada de desligar por etapa.
- **Critério de sucesso**: por padrão 2xx; o usuário pode listar os status aceitos.

**Nova tentativa** (RN-E06)
- Temporárias: timeout, erro de rede, 5xx e 429 (respeitando `Retry-After`). Definitivas: demais 4xx e erro de configuração.
- Método não idempotente (POST, PATCH) **não repete por padrão**; o usuário liga a repetição por etapa e pode pedir um header de chave de idempotência gerado pelo Noctua (`Idempotency-Key`, estável entre as tentativas da mesma etapa).

**Retorno** (RN-S12)
- `status`, `cabecalhos`, `corpo` (se JSON, acessível por campo: `{etapas.chave.corpo.campo}`) e `duracao_ms`. O usuário pode declarar campos extraídos do corpo, validados pelo schema tipado de `add-typed-step-outputs`, com caminho do erro.
- Resposta fora do critério de sucesso falha a etapa, respeitando as regras de nova tentativa.
- Corpo bruto: decidir se é guardado (com limite e retenção, ver `data-retention`) ou só os campos declarados. Recomende, com cuidado para dados pessoais.

**Prévia**: botão "Testar requisição" na edição, com dados de exemplo e sem salvar, mostrando request e response mascarados.

## Segurança (decisão de design obrigatória)
- **SSRF**: a URL pode vir de marcadores alimentados por saída de LLM. Bloquear por padrão loopback, redes privadas, link-local e metadados de nuvem (`169.254.169.254`), conferindo o IP **depois da resolução de DNS e a cada redirect**. Allowlist de hosts nas configurações da instância (caso de uso legítimo: `localhost:3000`). Esse módulo de checagem será reutilizado pelas duas changes seguintes, então deixe-o como serviço próprio, atrás de uma interface.
- Só `http` e `https`; sem `file:`, `ftp:` etc.
- Headers sensíveis (`Authorization`, `Cookie`, `X-Api-Key`…) mascarados no histórico e nos logs por padrão.
- **Efeito externo**: a etapa conta como efeito externo em RN-S27, então "seguir automaticamente" na expiração de aprovação (RN-S26) **não** pode apontar para ela (conferido ao salvar e ao ativar). Incluí-la no **resumo de efeitos** (RN-S29), com método e host de destino.
- Uma automação só com etapas HTTP ativa mesmo sem o Claude Code pronto, como a de e-mail (RN-D14).

## Integrações
- Condições, ramificações, repetição por item (RN-S05, RN-S14, RN-S17): status e campos do corpo servem de entrada de condição (`status == 200`, `corpo.campo >= 7`).
- Opcional (RN-S10), atraso/horário (RN-S07) e aprovação (RN-S08) funcionam sem mudança.
- Exportação/importação (ADR-09): a definição viaja; **valores de segredo nunca viajam**; importar deixa referências de segredo pendentes, com aviso, e bloqueia só a ativação (como RN-D15).
- Assistente de automações (RN-I01, ADR-10): decidir se cria etapas HTTP. Se criar, recebe só os **nomes** dos segredos e o `ProposalGuard` valida host e segredos inexistentes.
- Frontend: tipo novo no editor de fluxo, editor de requisição (método, URL, abas Headers/Params/Body, seletor de segredos, critério de sucesso, campos de retorno, "Testar requisição"). Seguir `Page → Hook → Service → api.ts` e componentes com `.styles.ts`.

## Fora de escopo
Polling e callback (changes seguintes); multipart e upload; OAuth e fluxos interativos; WebSocket/SSE; mTLS; importar coleções Postman/OpenAPI; webhook como gatilho de início de automação.

## Entregáveis
- `proposal.md`, `design.md`, `tasks.md` e specs em `openspec/changes/add-http-sync-step/`. Capability nova `http-step`, com deltas em `step-execution`, `secrets`, `automation-portability` e `frontend-flow-editor`.
- Regras com prefixo **RN-H** (livre hoje), em `docs/02 - Regras de negócio/Etapas HTTP.md`; as regras do modelo de requisição, segredos, SSRF e retorno ficam numeradas para as outras duas changes citarem. Atualizar `Etapas e cascata.md` e `Execuções e retorno.md`.
- `design.md`: modelo de domínio (value objects da requisição e da resposta), `IHttpStepClient` e o serviço de checagem de destino em Infrastructure, o que fica **extensível** para polling e callback, e as alternativas descartadas.
- Backend conforme o CLAUDE.md: Clean Architecture/CQRS, regra nos agregados, `ErrorOr<T>`, mensagens em português, `IClock`, repositórios via `IUnitOfWork`.
- **Testes**: SQLite real em arquivo temporário; **nunca** o Claude real nem a internet. Servidor HTTP local de teste (Kestrel em porta efêmera) como alvo: sucesso, redirect, timeout, 5xx, 429 com `Retry-After`, resposta grande demais. Cobrir também SSRF (loopback e redirect para IP privado, DNS que resolve para IP privado), mascaramento de segredo e header sensível, POST sem repetição por padrão, importação sem segredo e repetição por item.

## Perguntas em aberto (responda com recomendação na proposta, sem parar para perguntar)
1. O corpo bruto da resposta é guardado ou só os campos declarados?
2. Onde a allowlist de hosts é configurada (instância inteira ou por automação)?
