# approval-policy Specification

## Purpose
Define como uma aprovação manual pendente se comporta quando o prazo vence, como o usuário pode ganhar tempo e o que ele vê antes de decidir. Estende `cascade-flow`.

## Requirements

### Requirement: Ação ao expirar
O sistema SHALL permitir que cada ligação com aprovação defina a ação ao expirar: **expirar** (padrão) ou **seguir automaticamente**; ao expirar com "expirar", a execução termina "Expirada" (RN-S09, RN-S26).

#### Scenario: Padrão
- **WHEN** a ligação não define ação ao expirar e o prazo vence
- **THEN** a execução termina "Expirada"

#### Scenario: Seguir automaticamente
- **WHEN** a ligação define "seguir" e o prazo vence sem resposta
- **THEN** a aprovação é registrada como aprovada automaticamente e a execução segue para a próxima etapa

### Requirement: Seguir automaticamente só em etapas sem efeito
O sistema SHALL recusar ao salvar a ação "seguir automaticamente" quando a etapa de destino tiver permissão de escrita, comandos, escrita na rede ou abertura de PR, e SHALL reavaliar essa regra ao ativar a automação (RN-S27, RN-A05).

#### Scenario: Destino com escrita
- **WHEN** o usuário escolhe "seguir" numa ligação cujo destino escreve no repositório
- **THEN** o salvamento é recusado com mensagem explicando que a etapa tem efeito externo

#### Scenario: Destino somente leitura
- **WHEN** o destino só pesquisa na web
- **THEN** a ação "seguir" é aceita

### Requirement: Prorrogar prazo
O sistema SHALL permitir prorrogar o prazo de uma aprovação pendente, respeitando o limite de prorrogações por aprovação (padrão 3); o aviso de 1 h antes é reenviado para o novo prazo (RN-S28, RN-S09).

#### Scenario: Prorrogação
- **WHEN** o usuário prorroga em 24 h uma aprovação que vence em 2 h
- **THEN** o prazo passa a ser o antigo mais 24 h e o aviso é reagendado

#### Scenario: Limite
- **WHEN** a aprovação já foi prorrogada 3 vezes
- **THEN** a quarta prorrogação é recusada com erro de negócio

#### Scenario: Aprovação já decidida
- **WHEN** a aprovação já foi aprovada, rejeitada ou expirou
- **THEN** prorrogar é recusado

### Requirement: Resumo de efeitos na revisão
O sistema SHALL mostrar, junto de cada aprovação pendente, as permissões efetivas da etapa que será liberada, comandos e sites liberados, espaço de trabalho e se ela repete por item (RN-S29, RN-P10).

#### Scenario: Etapa de código
- **WHEN** a próxima etapa abre PR no repositório do Kerdos
- **THEN** o painel lista escrita no repositório, comandos de teste e git, e o caminho do espaço de trabalho

### Requirement: Registro de aprovação automática
O sistema SHALL registrar no histórico da execução e da etapa quando uma aprovação foi automática, com o motivo "prazo vencido" (RN-E09).

#### Scenario: Histórico
- **WHEN** uma aprovação segue automaticamente
- **THEN** o histórico mostra "aprovada automaticamente em <data e hora>" sem usuário associado
