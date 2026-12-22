# workspaces Specification

## Purpose
Define quais pastas e repositórios da máquina o Noctua pode usar como espaço de trabalho das etapas, e como cada um deve ser tratado.

## Requirements

### Requirement: Cadastro de espaço de trabalho
O sistema SHALL permitir cadastrar um espaço de trabalho com nome único, caminho absoluto de uma pasta existente e descrição opcional, detectando automaticamente se é um repositório git.

#### Scenario: Pasta comum
- **WHEN** o usuário cadastra `~/planilhas` que existe e não tem `.git`
- **THEN** o espaço é criado com tipo "pasta"

#### Scenario: Repositório git
- **WHEN** o usuário cadastra `~/projetos/kerdos`, que é um repositório git
- **THEN** o espaço é criado com tipo "repositório" e a branch base sugerida é a branch padrão do repositório

#### Scenario: Caminho inexistente ou relativo
- **WHEN** o usuário informa um caminho que não existe ou não é absoluto
- **THEN** a resposta é 400 com o motivo em português

#### Scenario: Nome repetido
- **WHEN** o usuário cadastra um espaço com nome já usado
- **THEN** a resposta é 409

### Requirement: Pastas sensíveis bloqueadas
O sistema SHALL recusar como espaço de trabalho a pasta pessoal inteira, a raiz do sistema, pastas de sistema, pastas de chaves e credenciais (`~/.ssh`, `~/.gnupg`, `~/.aws`, `~/.config/gcloud`, `~/.claude`, `~/.kube`), a pasta de dados do Noctua e qualquer pasta que as contenha, resolvendo links simbólicos antes da checagem (RN-P02).

#### Scenario: Pasta pessoal
- **WHEN** o usuário tenta cadastrar `~`
- **THEN** a resposta é 400 informando que a pasta é sensível

#### Scenario: Link simbólico para pasta sensível
- **WHEN** o usuário cadastra `~/atalho`, que aponta para `~/.ssh`
- **THEN** a resposta é 400

#### Scenario: Pasta que contém pasta sensível
- **WHEN** o usuário cadastra `/Users` (que contém a pasta pessoal)
- **THEN** a resposta é 400

### Requirement: Configuração de repositório
O sistema SHALL guardar, para espaços do tipo repositório, a branch base e a política para alterações locais não salvas: **cópia isolada** (padrão) ou **falhar com aviso** (RN-P06, RN-P07).

#### Scenario: Branch base inexistente
- **WHEN** o usuário define a branch base `release` que não existe no repositório
- **THEN** a resposta é 400

### Requirement: Verificação de disponibilidade
O sistema SHALL indicar, ao listar ou consultar espaços, se o caminho ainda existe e é acessível.

#### Scenario: Pasta removida do disco
- **WHEN** a pasta de um espaço cadastrado foi apagada fora do Noctua
- **THEN** a consulta mostra o espaço como "indisponível"

### Requirement: Exclusão protegida
O sistema SHALL recusar com 409 a exclusão de um espaço de trabalho usado por alguma automação ativa, informando quais automações o usam.

#### Scenario: Espaço em uso
- **WHEN** o usuário exclui um espaço usado pela automação ativa "Novas features do Kerdos"
- **THEN** a resposta é 409 citando a automação
