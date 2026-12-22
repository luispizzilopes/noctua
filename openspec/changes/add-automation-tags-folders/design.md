## Context

RN-A04 define etiquetas livres e `add-automation-authoring` e `add-run-engine` já filtram por etiqueta. `add-automation-import-export` define o arquivo de exportação. Hoje a etiqueta é texto na automação; esta mudança dá identidade a ela e adiciona pastas e lote sem tocar no motor de execução.

## Goals / Non-Goals

**Goals:** listas navegáveis com dezenas de automações, etiquetas consistentes, operar em grupo com segurança.

**Non-Goals:** pastas compartilhando permissões ou variáveis (herança de configuração), uma automação em várias pastas, ordenação manual de pastas, etiquetas hierárquicas.

## Decisions

- **`Folder` como agregado** (`Id`, `Name`, `ParentId?`, `Path` materializado, `Depth`). Regras no domínio: nome único por pai, profundidade máxima 3, sem ciclos, e `Move` recalcula `Path` dos descendentes. `Path` materializado simplifica o filtro "pasta com subpastas" (`Path LIKE 'x/%'`).
- **`Automation.FolderId?`**, sem navegação reversa: o agregado `Folder` não carrega a lista de automações.
- **`Tag` com identidade** (`Id`, `Name`, `NormalizedName` único, `Color?`) e tabela de junção com a automação. Antes de migrar, a tarefa 1.1 confirma a representação atual (lista de textos no agregado); a migration cria as etiquetas a partir dos valores existentes, normalizando e unificando grafias.
- **Normalização** em um único ponto (`TagName.Create`), reaproveitado por comandos, importação e filtros.
- **Mesclar etiqueta** é um comando próprio que reaponta a junção em uma transação, sem duplicar relações, e remove a de origem.
- **Lote**: `BulkAutomationCommand { Selector, Action }` onde `Selector` é seleção explícita, pasta (com descendentes) ou etiqueta. O handler é fino e delega a um caso de uso que chama o mesmo comportamento do agregado `Automation` por item; devolve `ErrorOr` por automação em uma lista de resultados, com um único `CommitAsync`. Pausar não interrompe execuções em andamento (RN-A07).
- **Filtro por pasta no histórico**: `ListRunsQuery` recebe `FolderId` e `IncludeSubfolders`, resolvendo as automações pelo `Path`.
- **Exportação**: o pacote ganha `tags: [nome]` e `pasta: "A/B"`; versão do formato sobe (RN-A16). Importação cria só pastas ausentes e as mostra no resumo (RN-A14), e nunca move automações existentes sem confirmação.

## Risks / Trade-offs

- [Migrar etiquetas existentes pode juntar grafias que o usuário queria separadas] → normalização só ignora caixa e espaços; resumo da migration registrado no log.
- [Lote muda muita coisa de uma vez] → confirmação com contagem, resultado por automação e nenhuma exclusão em lote.
- [Pasta com muitas subpastas deixa a árvore pesada] → limite de 3 níveis e carregamento da árvore em uma única query.

## Migration Plan

Migration `AddFoldersAndTags` cria `Folders`, `Tags`, `AutomationTags`, acrescenta `FolderId` em `Automations` e converte as etiquetas existentes. Reversão manual descrita no `Persistência.md`.
