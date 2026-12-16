## 1. Domínio

- [ ] 1.1 Agregado `Workspace` (nome, caminho, tipo, branch base, política de alterações locais) e `WorkspaceErrors`; verificar com testes de Domain
- [ ] 1.2 Serviço `SensitivePathPolicy` com a lista de pastas bloqueadas e regra de ancestral; verificar com testes cobrindo `~`, `/`, `~/.ssh`, `/Users` e `~/projetos`
- [ ] 1.3 Agregado `Secret` (nome validado, valor cifrado, datas) e `SecretErrors`; verificar com testes de formato de nome
- [ ] 1.4 Interfaces `IPathResolver`, `IGitService.InspectAsync`, `ISecretProtector`, `ISecretMasker`, `IWorkspaceUsageChecker`, `ISecretUsageChecker`; verificar compilação

## 2. Infrastructure

- [ ] 2.1 `PathResolver` com resolução de symlinks; verificar com teste criando link temporário para pasta bloqueada
- [ ] 2.2 `GitCliService.InspectAsync` (é repositório? branch padrão? branches existentes); verificar com repositório git temporário
- [ ] 2.3 `DataProtectionSecretProtector` com chaves em `NoctuaPaths.Keys`; verificar que o banco não contém o valor e que outra pasta de chaves não decifra
- [ ] 2.4 `SecretMasker`; verificar com teste de substituição de múltiplos segredos e valores curtos
- [ ] 2.5 Configurações EF, repositórios e migration `AddWorkspacesAndSecrets`; verificar em SQLite real

## 3. Casos de uso e API

- [ ] 3.1 Create/Update/Delete/List/Get de `Workspace` com validators e indicação de disponibilidade; verificar com testes de integração (400 sensível, 409 nome, indisponível)
- [ ] 3.2 Create/UpdateValue/Delete/List de `Secret` sem nunca serializar o valor; verificar que nenhuma resposta contém o valor
- [ ] 3.3 Exclusão protegida via `IWorkspaceUsageChecker`/`ISecretUsageChecker` (implementação nula por enquanto); verificar com teste usando checker falso que retorna uso
- [ ] 3.4 `WorkspaceController` e `SecretController`; verificar no Swagger e com testes de integração autenticados
