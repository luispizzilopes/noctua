# model-profiles Specification

## Purpose
Permite ao usuário definir perfis de modelo reutilizáveis entre etapas, com perfil padrão, precedência clara e modelo reserva para quando o principal falhar.

## Requirements

### Requirement: Cadastro de perfil de modelo
O sistema SHALL permitir criar perfis com nome único, modelo, nível de esforço opcional (baixo, médio, alto), limite de turnos por etapa (1 a 200, padrão 30) e modelo reserva opcional diferente do principal (RN-M01, RN-M04).

#### Scenario: Perfil válido
- **WHEN** o usuário cria "Profundo" com modelo `opus`, esforço alto, 60 turnos e reserva `sonnet`
- **THEN** o perfil é criado e aparece na listagem

#### Scenario: Reserva igual ao principal
- **WHEN** o usuário define o reserva igual ao modelo principal
- **THEN** a resposta é 400

### Requirement: Perfis iniciais
O sistema SHALL criar, na configuração inicial, os perfis "Rápido", "Equilibrado" e "Profundo", com "Equilibrado" como perfil padrão da instância.

#### Scenario: Instância nova
- **WHEN** o usuário lista os perfis logo após a configuração inicial
- **THEN** os três perfis existem e "Equilibrado" está marcado como padrão

### Requirement: Perfil padrão da instância
O sistema SHALL ter sempre exatamente um perfil padrão, que o usuário pode trocar por outro perfil existente.

#### Scenario: Troca de padrão
- **WHEN** o usuário marca "Rápido" como padrão
- **THEN** "Rápido" passa a ser o único perfil padrão

### Requirement: Precedência de perfis
O sistema SHALL resolver o perfil de uma etapa na ordem: perfil da etapa, perfil da automação, perfil padrão da instância (RN-M02).

#### Scenario: Etapa sem perfil
- **WHEN** a etapa não define perfil e a automação define "Profundo"
- **THEN** a etapa usa "Profundo"

#### Scenario: Nenhum definido
- **WHEN** nem a etapa nem a automação definem perfil
- **THEN** a etapa usa o perfil padrão da instância

### Requirement: Modelo reserva
O sistema SHALL usar o modelo reserva do perfil quando o principal estiver indisponível ou com limite atingido, registrando a troca na execução (RN-M04).

#### Scenario: Principal indisponível
- **WHEN** o modelo principal falha como indisponível e o perfil tem reserva
- **THEN** a mesma tentativa é refeita com o reserva e a etapa registra "modelo trocado pelo reserva"

### Requirement: Modelo que deixou de existir
O sistema SHALL manter ativas as automações cujo perfil aponte para modelo não aceito pelo Claude Code, usando o reserva ou, na falta dele, o modelo do perfil padrão, e gerando um aviso (RN-M05).

#### Scenario: Modelo removido sem reserva
- **WHEN** o modelo do perfil "Profundo" deixa de ser aceito e o perfil não tem reserva
- **THEN** a etapa roda com o modelo do perfil padrão e é gerado o aviso "modelo indisponível ou trocado pelo reserva"

### Requirement: Exclusão protegida
O sistema SHALL recusar com 409 a exclusão do perfil padrão ou de um perfil usado por alguma automação ou etapa, citando onde é usado.

#### Scenario: Perfil em uso
- **WHEN** o usuário exclui "Profundo", usado pela etapa "Implementar" da automação "Novas features do Kerdos"
- **THEN** a resposta é 409 citando a automação e a etapa

### Requirement: Provedor preparado para expansão
O sistema SHALL guardar o provedor de cada perfil e aceitar apenas "anthropic" na versão inicial (RN-M08).

#### Scenario: Provedor não suportado
- **WHEN** o usuário cria um perfil com provedor "openai"
- **THEN** a resposta é 400 informando que só a Anthropic é suportada
