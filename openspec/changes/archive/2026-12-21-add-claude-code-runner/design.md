## Context

ADR-05 fixa o uso do `claude` CLI em vez da API. O formato `stream-json` emite uma linha JSON por mensagem (`system/init`, `assistant` com blocos `text`/`tool_use`, `user` com `tool_result`, `result` final com `usage`, `total_cost_usd`, `duration_ms`, `is_error`). Ver `docs/06 - Arquitetura/Integração com Claude Code.md`.

## Goals / Non-Goals

**Goals:** adaptador isolado, totalmente testável com CLI falso; classificação de falhas confiável; status do ambiente.

**Non-Goals:** decidir permissões a partir do tipo de ação (fica em `add-step-execution`); gravar log em arquivo; publicar eventos no SignalR.

## Decisions

Validadas contra o `claude` 2.1.287 real com chamadas de **custo zero** (modelo inexistente, que a API recusa antes de gastar tokens) e `--help`/`auth status`, que não chamam a API. Os testes automáticos nunca chamam o Claude real.

**Processo**
- **`System.Diagnostics.Process` com `ArgumentList`** (sem shell). A produção dos eventos roda numa tarefa própria ligada ao consumidor por um `Channel`: quem enumera pode parar quando quiser (o `finally` mata o processo) e o cancelamento do chamador vira falha "cancelada" no fim do stream, nunca exceção.
- **A instrução vai sempre por stdin** (o design original usava argumento abaixo de 100 KB). Ela já traz os segredos resolvidos (`{segredos.X}`) e um argumento ficaria visível a qualquer usuário local em `ps`/`/proc` (RN-P10). O CLI aceita o prompt só por stdin (confirmado). Stdin, stdout e stderr são tratados juntos para o pipe de um não travar o outro.
- **O stdin é sempre fechado**: sem EOF o CLI espera 3 s ("no stdin data received") e, com prompt por stdin, esperaria para sempre.
- **Encerramento**: `Process.Kill(entireProcessTree: true)` no tempo máximo e no cancelamento, verificado nos testes com um neto vivo. O design previa iniciar o processo em novo grupo; o .NET não expõe isso e a árvore já é percorrida pelo `Kill`. Um neto que segure o pipe aberto não prende a execução: depois de uma tolerância de 2 s a leitura é interrompida.
- **Ambiente**: herda o do Noctua (o login do usuário continua valendo) e acrescenta só `NOCTUA_RUN_ID`. Nenhuma leitura de `~/.claude` (testado: o ambiente chega ao CLI como estava, com ou sem `ANTHROPIC_API_KEY`).

**Argumentos (`ClaudeCommandBuilder`)**
- `-p --output-format stream-json --verbose`, `--model`, `--effort` (existe no CLI; o design não o previa), `--max-turns` (aceito mas oculto no `--help`), `--allowedTools`/`--disallowedTools` (variádicos: um argumento por regra), `--append-system-prompt=<texto>` (forma com `=`, para o texto nunca ser lido como outra opção).
- **Permissão**: só `--permission-mode acceptEdits` quando a escrita está liberada. O CLI não aceita `default` (as opções são `acceptEdits, auto, bypassPermissions, manual, dontAsk, plan`); omitir a opção é o padrão e, sem ninguém para responder, o Claude Code nega o que não foi liberado, que é o que RN-P05 pede. `--dangerously-skip-permissions` só com `Unrestricted`.
- **Integrações (MCP)**: sem nenhuma liberada, `--mcp-config '{"mcpServers":{}}' --strict-mcp-config` inline (sem arquivo temporário). Isso importa de verdade: sem o modo estrito o CLI carrega os conectores da conta claude.ai; com ele, só as ferramentas nativas (confirmado). Com integrações liberadas não dá para ser estrito (as definições dos servidores estão na configuração do Claude Code, que o Noctua não lê): vira a regra `mcp__<servidor>` em `--allowedTools` e todo o resto continua negado por padrão. Limitação aceita: nesse caso os servidores do usuário são carregados mesmo que a etapa use só um.
- **Validação**: nada que vem de uma automação vira opção do CLI. Modelo (`ClaudeModelName`, no Domain), regras de ferramenta e nomes de integração precisam começar por letra ou número, sem caracteres de controle; o mesmo vale para o endpoint de teste de modelo.

**Stream (`StreamJsonParser`)**
- Uma instância por execução, tolerante: o que não reconhece vira `ClaudeRaw`. Os hooks do usuário rodam em modo `-p` e aparecem como eventos `system` (`hook_started`, `hook_response`); `init` também vira `Raw`.
- **`result.subtype` vem `"success"` mesmo com `is_error: true`.** Por isso a classificação usa `is_error`, `api_error_status`, `terminal_reason` e o campo `error` da mensagem do assistente (`model_not_found`, `rate_limit`, `authentication_failed`...). A mensagem de erro de API vem como texto do assistente com `is_api_error_message`; ela não é resposta do modelo e não vira `ClaudeText`.
- **Negações**: a lista autoritativa é `result.permission_denials` (campo confirmado). Em tempo real também se detecta o `tool_result` de erro com "requested permissions to use X" (texto documentado, não observado), sem repetir o que a lista traz.
- **Consumo**: tokens de `usage`, custo de `total_cost_usd`; o modelo efetivo é o que mais gastou tokens em `modelUsage` (o resultado pode misturar modelos), com a última mensagem real e o `init` como alternativas.
- Evento extra `ClaudeStarted(Unrestricted)`, para o selo de "sem restrições" (RN-P04) e como sinal de que o processo subiu.

**Falhas (`ClaudeErrorClassifier`)**
- Regras por sinal, do mais confiável ao menos: `error` do assistente, status HTTP, marca `[claude-code:unrecognized_model]` no stderr e, por último, o texto. Desconhecido é temporário com uma única nova tentativa (`MaxRetries = 1`). Além dos tipos da spec há `InsufficientCredit` e `MaxTurnsReached` (configuração), que o CLI real distingue.
- **Limite de uso**: dois formatos de horário de liberação, `...limit reached|<epoch>` (exato) e `resets 3pm (zona)` (hora local, interpretada no fuso da própria mensagem ou, sem ele, no da instância via `IInstanceTimeZoneProvider`; trata horário de verão). Esses textos vêm da documentação do Claude Code e não foram observados (não há como provocar um limite de uso de forma segura); se o formato mudar, a falha continua sendo "limite de uso", só sem horário.
- `Detail` guarda o texto original do Claude Code (até 1000 caracteres); `Message` é a orientação em português.

**Ambiente e modelos**
- **`ClaudeEnvironmentProbe`**: `claude --version`; a forma de acesso vem só de `ANTHROPIC_API_KEY` no ambiente; "pronto" vem de `claude auth status --json`, **do qual só o booleano `loggedIn` é lido** (a resposta traz e-mail, organização e plano, que são descartados sem guardar nem expor; testado com dados falsos). Com chave de API não se chama `auth status`. CLI antigo sem `auth status` é considerado pronto, com uma nota. Resultado em cache por 30 s.
- **Modelos**: `ListModelsAsync` lê os apelidos de `claude --help` (`fable`, `opus`, `sonnet` no 2.1.287), então acompanha a versão instalada; "modelos já usados com sucesso" ficou para quando houver execuções registradas (`add-step-execution`). `TestModelAsync` foi acrescentado à interface: chamada mínima (1 turno) numa pasta temporária que é apagada; modelo recusado é resultado (`Accepted = false`, com a mensagem do CLI), e só o que impede concluir (limite, rede, CLI ausente, login) vira erro.
- **Versão mínima do CLI**: não imposta. Testado com 2.1.287; uma opção que a versão instalada não conheça vira `InvalidArguments` com a mensagem do CLI, e a versão aparece no status.

**Testes**
- **CLI falso**: um script bash gerado por teste, com os parâmetros embutidos (não variáveis de ambiente, que seriam compartilhadas entre testes paralelos). Reproduz fixtures, imita `--version`, `--help` e `auth status`, e registra argumentos exatos, stdin, pasta, `NOCTUA_RUN_ID` e se viu `ANTHROPIC_API_KEY`. O design previa uma ferramenta dotnet.
- **Fixtures**: `modelo-inexistente.jsonl` e `ajuda.txt` derivadas da saída real (sem hooks nem dados do usuário); as demais seguem o formato real e a documentação.
- A fábrica de testes de integração aponta o `claude` para um binário inexistente por padrão: nem os comandos locais do CLI real rodam em teste.

## Risks / Trade-offs

- [Formato do stream-json muda entre versões do CLI] → parser tolerante, eventos brutos para tipos desconhecidos, versão exibida no status.
- [Mensagens de erro do CLI mudam] → o classificador usa primeiro campos estruturados (`error`, `api_error_status`, `terminal_reason`) e só depois texto, com fallback conservador (uma nova tentativa); fixtures atualizáveis.
- [Teste de modelo consome uso da conta] → só sob ação explícita do usuário, 1 turno, sem ferramentas.
- [O CLI roda com a configuração do usuário: hooks e `CLAUDE.md` do espaço de trabalho executam em cada etapa] → não se usa `--bare` porque ele desliga o login por conta (OAuth); fica documentado que hooks do usuário rodam em automações.
- [Etapa com integração liberada carrega todos os servidores MCP do usuário] → a permissão por regra impede o uso dos não liberados; isolar de verdade exigiria o Noctua gerir as próprias definições de MCP.

## Open Questions

- Formato real da mensagem de limite de uso: só se saberá quando acontecer. As duas formas documentadas estão cobertas por teste; confirmar na primeira ocorrência e acrescentar a fixture.
