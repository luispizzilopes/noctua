## Context

Depende do adaptador do CLI (`add-claude-code-runner`), que expõe sugestões e teste de modelos. A precedência é usada no motor de execução (`add-step-execution`), mas o serviço de resolução nasce aqui para ser testado isolado.

## Goals / Non-Goals

**Goals:** agregado, resolução e regras de exclusão.

**Non-Goals:** executar a troca para o reserva durante a etapa (o pipeline em `add-step-execution` usa o resultado desta resolução); custos por modelo (em `add-usage-and-retention`).

## Decisions

- **`ModelProfileResolver` como serviço de domínio puro**: recebe perfil da etapa, da automação e padrão e devolve `ResolvedModel { Profile, Model, Fallback }`. Sem I/O.
- **Padrão guardado em `InstanceSettings.DefaultModelProfileId`** em vez de flag no perfil: garante "exatamente um" sem varrer a tabela.
- **Esforço**: enum opcional mapeado pelo `ClaudeCommandBuilder`; ignorado se o modelo não suportar (sem erro).
- **`IModelProfileUsageChecker`** com implementação nula até `add-automation-authoring`.
- **Modelo como texto livre** validado por regex simples (`[a-z0-9.\-\[\]]+`); a validação real é o teste sob demanda (RN-M03).

## Risks / Trade-offs

- [Usuário digita modelo errado e só descobre na execução] → a interface oferece "testar modelo" e a ativação (`add-automation-authoring`) avisa se o último teste falhou.

## Migration Plan

Migration `AddModelProfiles` cria `ModelProfiles` e a coluna `DefaultModelProfileId`; a configuração inicial semeia os três perfis.
