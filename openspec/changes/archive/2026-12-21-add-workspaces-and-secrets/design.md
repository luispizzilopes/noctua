## Context

Depende da autenticação local (`add-local-instance-access`). As automações ainda não existem; por isso a checagem de uso de espaços e segredos fica atrás de interfaces que `add-automation-authoring` implementa. Ver `docs/02 - Regras de negócio/Permissões e segurança.md`.

## Goals / Non-Goals

**Goals:** cadastros seguros, política de pastas sensíveis testável, cofre cifrado e mascaramento reutilizável.

**Non-Goals:** criar pasta temporária, branch ou worktree durante a execução (ficam em `add-step-execution`); importar segredos de gerenciadores externos.

## Decisions

- **`SensitivePathPolicy` como serviço de domínio puro** recebendo caminhos já absolutos e as pastas pessoal e de dados; a resolução de links fica num `IPathResolver` da Infrastructure. Assim o domínio é testável sem disco.
- **Resolução de links por componente**: `FileSystemInfo.ResolveLinkTarget(true)` só resolve o último componente; o `PathResolver` percorre o caminho segmento a segmento (limite de 40 saltos, detecta ciclos). É necessário de verdade: no macOS `/var` é um link para `/private/var`.
- **Duas checagens, nesta ordem**: primeiro o caminho como foi digitado (assim `~/.ssh` é "sensível" mesmo se não existir, e a resposta não revela existência), depois o destino canônico (um atalho comum para uma pasta sensível). A pasta pessoal e a de dados entram na política também em forma canônica. Comparação sem distinção de maiúsculas (`.SSH` é `.ssh` no macOS e no Windows).
- **Regra "contém pasta sensível"**: recusa a pasta pessoal inteira, a raiz, qualquer ancestral da pasta pessoal ou de uma pasta sensível (`/Users`, `~/.config`) e tudo que está dentro das pastas de credenciais; aceita subpastas comuns da pasta pessoal (`~/projetos`). Além das pastas da spec, a lista inclui `~/.azure`, `~/.docker`, `~/.config/gh` (token do GitHub CLI), `~/.password-store`, `~/Library/Keychains` e `~/.local/share/keyrings`; pastas de sistema: `/etc /bin /sbin /usr /lib /lib64 /boot /dev /proc /sys /System /Library /private/etc`. Windows fica fora desta versão.
- **Detecção de repositório** via `IGitService.InspectAsync`, que só roda o git quando a **própria pasta** tem `.git` (diretório ou arquivo, o caso de worktrees): uma subpasta de repositório é tratada como pasta comum, e pastas comuns não gastam um processo. Com `.git`, `rev-parse --show-toplevel` valida o repositório, `for-each-ref` lista as branches (locais e remotas, sem o prefixo do remoto) e a branch padrão vem de `symbolic-ref refs/remotes/origin/HEAD`, com fallback para a branch atual (nula em HEAD solto). Git ausente só é erro quando a pasta precisa dele.
- **Branch base**: obrigatória para repositório e validada contra as branches existentes; recusada para pasta comum; repositório sem nenhuma branch (sem commits) é recusado com mensagem própria.
- **Data Protection** com `FileSystemXmlRepository` apontando para `NoctuaPaths.Keys` (configurado de forma preguiçosa, como o `NoctuaPaths`) e propósito `Noctua.Secrets.v1`. A pasta `keys/` fica com permissão 700. Falha de decifragem vira estado "ilegível" (`ISecretProtector.TryUnprotect`), não exceção; a API mostra `readable: false` e o valor é recadastrado com `PUT`.
- **`ISecretMasker` + `ISecretMaskerFactory`**: o mascarador é imutável e guarda os valores já decifrados; a fábrica o monta a partir do cofre (ignorando segredos ilegíveis) e o motor cria um por execução. Substitui o valor cru e as formas escapadas para JSON (os logs são JSONL), do maior para o menor, inclusive valores com menos de 4 caracteres.
- **`ISecretResolver`** (não estava nas tarefas, mas é requisito da spec "Referência por nome"): lê os valores atuais do cofre a cada chamada, sem cache, e devolve erro de configuração citando o nome para segredo inexistente ou ilegível. `SecretReferences` extrai e substitui `{segredos.NOME}`. O renderizador de instruções (`add-step-execution`) usa os dois.
- **`IWorkspaceUsageChecker` / `ISecretUsageChecker`** no Domain com implementação nula (sem uso) até `add-automation-authoring`.
- **Um caminho, um espaço de trabalho**: o caminho canônico é único (inclusive via link simbólico), porque duas entradas para a mesma pasta burlariam a trava de escrita de RN-L02. Nome e caminho são únicos sem distinção de maiúsculas (`COLLATE NOCASE`).
- **Erros de entrada (400) antes dos conflitos (409)**; a edição reconfere o caminho inteiro, como o cadastro, então renomear um espaço cuja pasta sumiu exige apontá-lo para uma pasta válida.
- **Política para alterações locais** é opcional na API: ausente ou nula vale `IsolatedCopy` no cadastro e "manter a atual" na edição.
- **Identidade**: espaços de trabalho por `Guid`; segredos pelo nome (`/secrets/{name}`), que é único e não muda. Listas paginadas e ordenadas por nome.

## Risks / Trade-offs

- [Mascaramento por substring pode falhar se o Claude transformar o valor (base64, partes)] → limitação documentada; a instrução ao Claude pede para nunca repetir segredos.
- [Lista de pastas sensíveis incompleta] → lista em `SensitivePathPolicy` fácil de ampliar, com testes por pasta; o link simbólico é resolvido antes da checagem, mas o caminho precisa ser conferido de novo a cada execução (TOCTOU), o que fica para `add-step-execution`.
- [Segredo de poucos caracteres mascara trechos comuns do texto] → aceito, é o que a regra pede; vale mais não vazar do que preservar o texto.

## Migration Plan

Migration `AddWorkspacesAndSecrets` cria `Workspaces` e `Secrets`.
