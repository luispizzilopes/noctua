## Context

Depende da autenticação local (`add-local-instance-access`). As automações ainda não existem; por isso a checagem de uso de espaços e segredos fica atrás de interfaces que `add-automation-authoring` implementa. Ver `docs/02 - Regras de negócio/Permissões e segurança.md`.

## Goals / Non-Goals

**Goals:** cadastros seguros, política de pastas sensíveis testável, cofre cifrado e mascaramento reutilizável.

**Non-Goals:** criar pasta temporária, branch ou worktree durante a execução (ficam em `add-step-execution`); importar segredos de gerenciadores externos.

## Decisions

- **`SensitivePathPolicy` como serviço de domínio puro** recebendo o caminho já canônico e a pasta pessoal; a resolução de symlink (`Path.GetFullPath` + `FileSystemInfo.ResolveLinkTarget(true)`) fica num `IPathResolver` da Infrastructure. Assim o domínio é testável sem disco.
- **Regra "contém pasta sensível"**: recusa qualquer caminho que seja ancestral da pasta pessoal ou de uma pasta sensível; aceita subpastas comuns da pasta pessoal (`~/projetos`).
- **Detecção de repositório** por `git rev-parse --show-toplevel` via `IGitService.InspectAsync`; branch padrão por `git symbolic-ref refs/remotes/origin/HEAD` com fallback para a branch atual.
- **Data Protection** com `PersistKeysToFileSystem(NoctuaPaths.Keys)` e propósito `Noctua.Secrets.v1`. Falha de decifragem vira estado "ilegível", não exceção.
- **`ISecretMasker`**: carrega os valores decifrados em memória por execução e substitui ocorrências (valores com menos de 4 caracteres também, para não vazar senhas curtas). Implementação simples com `string.Replace` ordenado por tamanho decrescente.
- **`IWorkspaceUsageChecker` / `ISecretUsageChecker`** no Domain com implementação nula (sem uso) até `add-automation-authoring`.

## Risks / Trade-offs

- [Mascaramento por substring pode falhar se o Claude transformar o valor (base64, partes)] → limitação documentada; a instrução ao Claude pede para nunca repetir segredos.
- [Lista de pastas sensíveis incompleta] → lista em `Defaults` fácil de ampliar; testes cobrem macOS e Linux.

## Migration Plan

Migration `AddWorkspacesAndSecrets` cria `Workspaces` e `Secrets`.
