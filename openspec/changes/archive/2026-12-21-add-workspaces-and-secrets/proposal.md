## Why

Etapas rodam sem ninguém olhando, então cada uma só pode ler e escrever em pastas que o usuário cadastrou (RN-P01), nunca em pastas sensíveis (RN-P02). Instruções também precisam usar segredos (tokens de API de terceiros, senhas de planilha) sem que eles apareçam em logs ou tarefas (RN-P10). Automações e o motor de execução dependem desses dois cadastros.

## What Changes

- Módulo `Workspace`: cadastro de pastas e repositórios git com nome único, caminho absoluto existente, tipo detectado (pasta ou repositório), branch base e política para repositório com alterações locais (cópia isolada ou falhar — RN-P07).
- `SensitivePathPolicy` bloqueando a pasta pessoal inteira, `~/.ssh`, `~/.gnupg`, `~/.aws`, `~/.config/gcloud`, `~/.claude`, a própria pasta de dados do Noctua, a raiz do sistema e pastas de sistema (RN-P02).
- Módulo `Secret`: cofre local com valores cifrados por ASP.NET Data Protection (chaves em `~/.noctua/keys/`), referenciados por nome; o valor nunca volta pela API (RN-P10).
- `ISecretMasker` para substituir valores de segredos por `••••` em qualquer texto, usado pelo log e pelos resultados nas mudanças seguintes.
- Contrato `IWorkspaceUsageChecker` para impedir exclusão de espaço de trabalho em uso (implementado de verdade em `add-automation-authoring`).

## Capabilities

### New Capabilities
- `workspaces`: cadastro e validação de espaços de trabalho, bloqueio de pastas sensíveis e configuração de repositórios (RN-P01, RN-P02, RN-P06 branch base, RN-P07 política).
- `secrets`: cofre local de segredos, referência por nome e mascaramento (RN-P10).

### Modified Capabilities
(nenhuma)

## Impact

- Domain: módulos `Workspace` e `Secret`; interfaces `ISecretProtector`, `ISecretMasker`, `IWorkspaceUsageChecker`.
- Infrastructure: `DataProtectionSecretProtector`, detecção de repositório git.
- API: `WorkspaceController`, `SecretController`.
- Migration `AddWorkspacesAndSecrets`. Depende de `add-local-instance-access`.
