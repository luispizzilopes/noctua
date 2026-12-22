# platform-foundation Specification

## Purpose
Define o contrato transversal da instância local do Noctua: onde os dados ficam, como o banco é preparado, como a API responde a erros, validação e paginação, e como o tempo é tratado.

## Requirements

### Requirement: Pasta de dados da instância
O sistema SHALL guardar todos os dados locais em `~/.noctua/` ou, quando a variável de ambiente `NOCTUA_HOME` estiver definida, na pasta indicada por ela, criando a estrutura (`noctua.db`, `logs/`, `tmp/`, `worktrees/`, `keys/`) quando não existir.

#### Scenario: Primeira inicialização sem NOCTUA_HOME
- **WHEN** a instância inicia pela primeira vez e `NOCTUA_HOME` não está definida
- **THEN** a pasta `~/.noctua/` é criada com as subpastas `logs`, `tmp`, `worktrees` e `keys` e o arquivo `noctua.db`

#### Scenario: Pasta personalizada
- **WHEN** a instância inicia com `NOCTUA_HOME=/tmp/noctua-x`
- **THEN** o banco e as subpastas são criados em `/tmp/noctua-x` e nada é escrito em `~/.noctua/`

### Requirement: Banco atualizado automaticamente
O sistema SHALL aplicar todas as migrations pendentes do banco SQLite antes de aceitar requisições.

#### Scenario: Banco de versão anterior
- **WHEN** a instância inicia com um `noctua.db` criado por uma versão anterior
- **THEN** as migrations pendentes são aplicadas e os dados existentes são preservados

### Requirement: Escuta apenas na própria máquina
O sistema SHALL aceitar conexões HTTP e SignalR somente em `127.0.0.1:15000`.

#### Scenario: Acesso pela rede
- **WHEN** outra máquina da rede tenta conectar no IP externo da máquina na porta 15000
- **THEN** a conexão é recusada porque nenhuma interface além de loopback está ouvindo

### Requirement: Erros de negócio padronizados
O sistema SHALL responder violações de regra de negócio com `ProblemDetails`, status HTTP coerente com o tipo do erro (400 validação, 404 não encontrado, 409 conflito) e mensagem em português, sem expor stack trace.

#### Scenario: Recurso inexistente
- **WHEN** o cliente pede um recurso com identificador inexistente
- **THEN** a resposta é 404 com `ProblemDetails` contendo o código do erro e uma mensagem em português

#### Scenario: Exceção inesperada
- **WHEN** ocorre uma falha não prevista durante a requisição
- **THEN** a resposta é 500 com `ProblemDetails` genérico e o detalhe fica apenas no log local

### Requirement: Validação de entrada
O sistema SHALL validar todo comando antes de executá-lo e, quando inválido, responder 400 listando cada campo inválido com mensagem em português, sem alterar nenhum dado.

#### Scenario: Campo obrigatório ausente
- **WHEN** um comando chega sem um campo obrigatório
- **THEN** a resposta é 400 com o nome do campo e a mensagem, e nenhuma escrita é feita no banco

### Requirement: Paginação de listagens
O sistema SHALL paginar listagens com parâmetros `page` (a partir de 1) e `pageSize` (padrão 20, máximo 100) e responder com os itens, a página, o tamanho e o total de itens.

#### Scenario: Página além do fim
- **WHEN** o cliente pede uma página maior que a última existente
- **THEN** a resposta traz a lista vazia e o total correto de itens

### Requirement: Tempo em UTC
O sistema SHALL gravar todas as datas em UTC e expô-las na API em ISO 8601 com indicação de fuso.

#### Scenario: Data devolvida pela API
- **WHEN** um recurso com data de criação é consultado
- **THEN** a data vem em ISO 8601 com sufixo `Z` ou deslocamento explícito

### Requirement: Escritas atômicas por operação
O sistema SHALL gravar todas as alterações de uma operação de uma só vez; se qualquer parte falhar, nenhuma alteração da operação permanece.

#### Scenario: Falha no meio da operação
- **WHEN** uma operação altera dois agregados e a gravação do segundo falha
- **THEN** nenhum dos dois agregados fica alterado no banco

### Requirement: Conflito de edição simultânea
O sistema SHALL detectar alterações concorrentes no mesmo agregado e repetir a operação automaticamente até 3 vezes antes de responder 409.

#### Scenario: Conflito transitório
- **WHEN** duas operações alteram o mesmo agregado ao mesmo tempo
- **THEN** a segunda é reexecutada sobre o estado atualizado e conclui sem erro para o cliente
