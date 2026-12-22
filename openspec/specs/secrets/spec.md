# secrets Specification

## Purpose
Guarda localmente, cifrados, os segredos que as automações usam, permitindo referenciá-los por nome sem que o valor apareça na API, em logs ou em tarefas (RN-P10).

## Requirements

### Requirement: Cadastro de segredo
O sistema SHALL permitir cadastrar um segredo com nome único no formato `[A-Z][A-Z0-9_]*`, valor não vazio e descrição opcional, guardando o valor cifrado.

#### Scenario: Cadastro válido
- **WHEN** o usuário cadastra `SHEETS_TOKEN` com um valor
- **THEN** o segredo é criado e o banco não contém o valor em texto puro

#### Scenario: Nome fora do formato
- **WHEN** o usuário cadastra o nome `meu token`
- **THEN** a resposta é 400

### Requirement: Valor nunca devolvido
O sistema SHALL não devolver o valor de nenhum segredo por nenhum endpoint; consultas mostram apenas nome, descrição e datas de criação e atualização.

#### Scenario: Listagem de segredos
- **WHEN** o usuário lista os segredos
- **THEN** a resposta não contém nenhum valor

### Requirement: Atualização e exclusão
O sistema SHALL permitir substituir o valor de um segredo e excluí-lo; a exclusão de um segredo referenciado por automação ativa é recusada com 409 citando as automações.

#### Scenario: Substituir valor
- **WHEN** o usuário informa novo valor para `SHEETS_TOKEN`
- **THEN** a próxima execução que referenciar o segredo usa o novo valor

### Requirement: Referência por nome
O sistema SHALL resolver referências `{segredos.NOME}` apenas no momento da execução, a partir do cofre, e SHALL tratar referência a segredo inexistente como erro de configuração.

#### Scenario: Segredo inexistente
- **WHEN** uma instrução referencia `{segredos.NAO_EXISTE}`
- **THEN** a resolução falha com erro de configuração que cita o nome, sem tentativa automática

### Requirement: Mascaramento de segredos
O sistema SHALL substituir qualquer ocorrência do valor de um segredo por `••••` em todo texto que for gravado em log, resultado, tarefa ou notificação.

#### Scenario: Claude ecoa o segredo
- **WHEN** a saída de uma etapa contém o valor de `SHEETS_TOKEN`
- **THEN** o log e o resultado gravados mostram `••••` no lugar do valor

### Requirement: Chaves de proteção locais
O sistema SHALL guardar as chaves de cifragem na pasta `keys/` da pasta de dados, de modo que copiar apenas o banco para outra máquina não permita ler os segredos.

#### Scenario: Banco copiado sem as chaves
- **WHEN** o `noctua.db` é aberto por uma instância com outra pasta de chaves
- **THEN** os segredos aparecem como "ilegíveis" e devem ser recadastrados
