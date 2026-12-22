# frontend-settings Specification

## Purpose
Telas de configuração da instância: acesso ao Claude, espaços de trabalho, cofre de segredos, limites, token e perfis de modelo.

## Requirements

### Requirement: Acesso ao Claude
O sistema SHALL mostrar o estado do `claude` CLI (versão, autenticação) e permitir testar um modelo, sem nunca pedir ou exibir credenciais da conta Claude.

#### Scenario: Testar modelo
- **WHEN** o usuário escolhe um modelo e pede o teste
- **THEN** o resultado (sucesso ou motivo da falha) é exibido

### Requirement: Espaços de trabalho
O sistema SHALL listar, criar, editar e excluir espaços de trabalho, com pastas sensíveis, e exibir os erros de validação da API (RN-P01 a RN-P03).

#### Scenario: Excluir em uso
- **WHEN** o usuário exclui um espaço usado por uma automação e a API recusa
- **THEN** a mensagem da API é exibida e o espaço continua na lista

### Requirement: Cofre de segredos
O sistema SHALL listar segredos apenas pelo nome, permitir criar, substituir e excluir, e nunca exibir o valor depois de salvo (RN-P06, RN-P07).

#### Scenario: Editar segredo
- **WHEN** o usuário abre um segredo existente
- **THEN** o campo de valor vem vazio e só é enviado se for preenchido

### Requirement: Limites e instância
O sistema SHALL permitir ver e alterar os limites e opções da instância (concorrência, retenção, silêncio, alertas do sistema, orçamento) e gerar novo token, avisando que o anterior deixa de valer na hora.

#### Scenario: Gerar novo token
- **WHEN** o usuário confirma "Gerar novo"
- **THEN** o novo token é mostrado uma única vez, guardado neste navegador e o anterior deixa de funcionar

### Requirement: Perfis de modelo
O sistema SHALL listar, criar, editar, excluir e definir como padrão perfis de modelo (modelo, esforço, turnos, reserva), sugerir modelos disponíveis e mostrar o consumo por modelo (RN-M01 a RN-M05, RN-M08).

#### Scenario: Definir padrão
- **WHEN** o usuário marca um perfil como padrão
- **THEN** a lista mostra apenas esse perfil como padrão
