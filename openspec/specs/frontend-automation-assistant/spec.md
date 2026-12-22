# frontend-automation-assistant Specification

## Purpose
Tela de conversa para pedir uma automação ao Claude, informar caminhos quando ele pedir, revisar a proposta e criar o rascunho.

## Requirements

### Requirement: Entrada pelo botão Criar com Claude
O sistema SHALL oferecer em Automações o botão "Criar com Claude", que abre `/automations/assistant`; o botão SHALL ficar desabilitado, com o motivo, quando o Claude Code não estiver pronto.

#### Scenario: Claude pronto
- **WHEN** o usuário clica em "Criar com Claude"
- **THEN** a tela de conversa abre com um campo de texto e exemplos do que pedir

#### Scenario: Claude indisponível
- **WHEN** o Claude não está instalado ou autenticado
- **THEN** o botão aparece desabilitado explicando o motivo e levando a Configurações

### Requirement: Conversa
O sistema SHALL mostrar a conversa em mensagens, enviar com Enter (Shift+Enter quebra a linha), mostrar que o Claude está respondendo, permitir cancelar a resposta e manter a conversa só na sessão da tela (sem salvar no servidor).

#### Scenario: Enviar descrição
- **WHEN** o usuário descreve a automação e envia
- **THEN** a mensagem aparece, o indicador de resposta é exibido e a resposta do Claude entra na conversa

#### Scenario: Aviso de consumo
- **WHEN** a tela é aberta
- **THEN** ela informa que cada resposta usa o Claude Code da conta do usuário

### Requirement: Cartão de pedido de caminho
O sistema SHALL exibir, quando o Claude pedir um caminho, um cartão com a descrição, o tipo esperado e um campo para informar o caminho; ao enviar, SHALL mostrar o resultado da validação (tipo e branch) ou o erro, e SHALL permitir informar outro.

#### Scenario: Informar repositório
- **WHEN** o Claude pede o repositório "archdraw" e o usuário informa um caminho válido
- **THEN** o cartão mostra "repositório git, branch main" e a conversa continua

#### Scenario: Caminho recusado
- **WHEN** o caminho é uma pasta sensível
- **THEN** o cartão mostra o motivo e mantém o campo para tentar de novo

### Requirement: Revisão e criação
O sistema SHALL exibir a proposta com o mesmo resumo da importação (etapas com instruções completas, permissões, comandos, sites, pendências e avisos) e as ações "Pedir ajustes" (volta à conversa) e "Criar rascunho"; criar SHALL levar ao editor da automação.

#### Scenario: Criar rascunho
- **WHEN** o usuário clica em "Criar rascunho"
- **THEN** a automação é criada como rascunho e o editor dela abre

#### Scenario: Pedir ajustes
- **WHEN** o usuário clica em "Pedir ajustes" e descreve a mudança
- **THEN** a conversa continua e uma nova proposta substitui a anterior

#### Scenario: Nome em conflito
- **WHEN** a criação informa que o nome já existe
- **THEN** a tela oferece criar com novo nome sugerido

### Requirement: Erros e limites
O sistema SHALL mostrar em português as falhas da conversa (Claude indisponível, resposta inválida, limite de turnos) sem perder o que o usuário digitou, e SHALL oferecer "Nova conversa" ao atingir o limite.

#### Scenario: Limite de turnos
- **WHEN** a conversa chega ao limite
- **THEN** a tela avisa e oferece iniciar uma nova conversa
