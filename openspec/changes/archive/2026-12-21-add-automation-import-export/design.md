## Context

O snapshot de versão de `add-automation-authoring` já serializa a definição completa. O formato de exportação reaproveita esse serializador, trocando identificadores locais por referências nominais.

## Goals / Non-Goals

**Goals:** formato estável e documentado, análise sem efeitos colaterais, pendências que bloqueiam ativação.

**Non-Goals:** assinatura digital do arquivo, catálogo online de automações, exportar tarefas ou histórico.

## Decisions

- **Formato** (JSON, UTF-8, extensão `.noctua.json`):
  ```json
  { "formatVersion": 1, "noctuaVersion": "x.y.z", "author": "...", "exportedAt": "...Z",
    "automations": [ { "name": "...", "definition": { ...snapshot sem ids... }, "pendencies": [...] } ],
    "modelProfiles": [ ... ], "boards": [ { "name": "...", "columns": ["..."] } ] }
  ```
  Etapas referenciam perfis e destinos **por nome**; espaços e segredos por **pendência** (`{ "kind": "workspace", "key": "kerdos", "expects": "repository" }`).
- **Análise em duas fases** sem estado no servidor: `POST /portability/import/analyze` recebe o arquivo e devolve o resumo + um `analysisHash` (SHA-256 do conteúdo). `POST /portability/import/confirm` recebe o mesmo arquivo, o hash e as decisões por conflito; o hash garante que o usuário confirmou exatamente o que viu. Alternativa (guardar análise em cache) descartada por simplicidade.
- **Pendências** como entidade `AutomationPendency` no agregado `Automation`; `Activate` falha enquanto houver alguma. `ResolvePendencyCommand` associa um espaço ou confirma a existência do segredo.
- **Perfis e quadros importados**: perfil com nome existente reaproveita o local (sem sobrescrever) salvo escolha "substituir"; quadro com nome existente reaproveita o local.
- **Arquivos de contexto** já são relativos ao espaço; caminhos absolutos encontrados em instruções não são reescritos, mas a análise os aponta como aviso.
- **Limite**: arquivo até 5 MB.

## Risks / Trade-offs

- [Instruções importadas podem conter comandos maliciosos] → resumo completo obrigatório, rascunho, permissões visíveis, modo sem restrições destacado; nada roda sem ativação explícita.
- [Evolução do snapshot quebra arquivos antigos] → migrador de `formatVersion` antes da desserialização.

## Migration Plan

Migration `AddAutomationPendencies` cria `AutomationPendencies` e a coluna `AuthorName` em `InstanceSettings`.
