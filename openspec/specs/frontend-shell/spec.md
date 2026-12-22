# frontend-shell Specification

## Purpose
Base da interface do Noctua: acesso por token local, tema, navegação, layout e componentes comuns usados por todas as telas.

## Requirements

### Requirement: Primeiro acesso por token local
O sistema SHALL exibir `/setup` quando não houver token local guardado e permitir informar o token gerado pela instância ou, sem token ativo na instância, criar a configuração inicial; o token SHALL ser guardado em `localStorage` na chave `noctua:token` e enviado em toda chamada à API (RN-P09).

#### Scenario: Sem token
- **WHEN** o usuário abre qualquer rota privada sem token guardado
- **THEN** é redirecionado a `/setup`

#### Scenario: Token válido
- **WHEN** o usuário informa um token aceito pela instância
- **THEN** o token é guardado e o usuário segue para o Painel

#### Scenario: Token recusado
- **WHEN** a API responde 401 a qualquer chamada
- **THEN** o token é removido e o usuário volta a `/setup` com aviso de que o token não é mais válido

### Requirement: Navegação e rotas
O sistema SHALL oferecer as rotas `/`, `/automations`, `/automations/new`, `/automations/:id`, `/runs`, `/runs/:id`, `/boards/:id?`, `/todos/:id?`, `/notifications`, `/model-profiles` e `/settings`, com menu lateral destacando a seção atual; rotas inexistentes SHALL mostrar página de não encontrado.

#### Scenario: Atualizar a página numa rota interna
- **WHEN** o usuário atualiza o navegador em `/runs/<id>`
- **THEN** a mesma tela é exibida, sem erro 404 do servidor

### Requirement: Tema claro e escuro
O sistema SHALL iniciar no tema escuro, permitir alternar para o claro e lembrar a escolha neste navegador.

#### Scenario: Alternar tema
- **WHEN** o usuário clica no botão de tema e recarrega a página
- **THEN** o tema escolhido continua aplicado

### Requirement: Erros e carregamento
O sistema SHALL mostrar mensagens em português vindas da API em toda falha de chamada, estados de carregamento e vazio nas listas, e uma tela de erro que não derruba o menu quando uma rota falha ao renderizar.

#### Scenario: Erro de validação
- **WHEN** a API responde 400 com uma mensagem de regra de negócio
- **THEN** a mensagem é exibida junto ao formulário ou como aviso

### Requirement: Entrega em processo único
O sistema SHALL ser gerado como arquivos estáticos publicados em `wwwroot` do backend, usando endereços relativos para a API e o hub, e em desenvolvimento SHALL encaminhar `/api` e `/hubs` para `127.0.0.1:15000`.

#### Scenario: Build de produção
- **WHEN** o build do frontend é publicado com o backend
- **THEN** abrir `http://127.0.0.1:15000` carrega a interface sem configuração extra
