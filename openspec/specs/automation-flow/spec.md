# automation-flow Specification

## Purpose
Define como as etapas de uma automação são compostas, ligadas em cascata e protegidas por permissões, e como seus gatilhos são declarados, garantindo que só fluxos válidos possam ser salvos.

## Requirements

### Requirement: Composição da etapa
O sistema SHALL exigir em toda etapa: nome único na automação, chave técnica `[a-z][a-z0-9_]*` única (usada em `{etapas.<chave>...}`), instrução, tipo de ação, permissões, tempo máximo, política de nova tentativa e formato de retorno; perfil de modelo, espaço de trabalho, arquivos de contexto e destino próprio são opcionais (RN-S01, RN-S03, RN-K03).

#### Scenario: Chave repetida
- **WHEN** duas etapas têm a chave `pesquisa`
- **THEN** a resposta é 400

#### Scenario: Arquivo de contexto fora do espaço
- **WHEN** um arquivo de contexto aponta para fora do espaço de trabalho da etapa
- **THEN** a resposta é 400

### Requirement: Tipos de ação com padrões
O sistema SHALL oferecer os tipos Pesquisa na web, Coleta de dados, Arquivos, Código em repositório, Planejamento, Script e Livre, e SHALL preencher, ao escolher o tipo, as permissões, o retorno esperado e o tempo máximo padrão do tipo (30 min; 90 min para Código), todos personalizáveis.

#### Scenario: Etapa de código
- **WHEN** o usuário cria uma etapa do tipo Código em repositório
- **THEN** ela recebe leitura e escrita no repositório, comandos de teste e git, envio de código e PR liberados, tempo máximo de 90 min e retorno com branch, link do PR e status dos testes

#### Scenario: Código sem repositório
- **WHEN** uma etapa do tipo Código usa um espaço do tipo pasta
- **THEN** a ativação é recusada citando a etapa

### Requirement: Permissões configuráveis por etapa
O sistema SHALL guardar por etapa as permissões ler arquivos (liberada), criar e alterar arquivos, excluir arquivos, buscar na web (com lista opcional de sites), executar comandos (lista de comandos permitidos), integrações MCP (lista por integração) e enviar código e abrir PR, todas bloqueadas por padrão salvo os padrões do tipo de ação (tabela "Permissões por etapa", RN-P01).

#### Scenario: Liberar exclusão
- **WHEN** o usuário libera "excluir arquivos" numa etapa do tipo Arquivos
- **THEN** a permissão fica liberada apenas nessa etapa

### Requirement: Modo sem restrições
O sistema SHALL permitir marcar uma etapa como "sem restrições" somente com confirmação dupla na mesma requisição (confirmação e texto do nome da etapa), e SHALL sinalizar a automação com selo de alerta enquanto alguma etapa estiver nesse modo (RN-P04).

#### Scenario: Confirmação incompleta
- **WHEN** o usuário marca "sem restrições" sem digitar o nome da etapa
- **THEN** a resposta é 400 e a etapa continua restrita

### Requirement: Formato de retorno
O sistema SHALL permitir definir campos de retorno com nome, tipo (texto, número, booleano, lista de textos, lista de objetos) e faixa opcional para números (RN-S12, RN-S13).

#### Scenario: Campo numérico com faixa
- **WHEN** o usuário define `relevancia: número 0–10`
- **THEN** o campo é salvo e fica disponível como `{etapas.<chave>.relevancia}` para as etapas seguintes

### Requirement: Ligações e condições
O sistema SHALL permitir ligar etapas com, em cada ligação: condição opcional sobre o resultado anterior (status, campo do retorno com operador, ou pergunta em linguagem natural), atraso ou horário de início opcional, e aprovação manual opcional (RN-S05, RN-S07, RN-S08).

#### Scenario: Condição sobre campo inexistente
- **WHEN** uma condição usa `relevancia >= 7` e a etapa de origem não define o campo `relevancia`
- **THEN** a resposta é 400

#### Scenario: Atraso e horário juntos
- **WHEN** uma ligação define atraso e horário de início ao mesmo tempo
- **THEN** a resposta é 400

### Requirement: Ramificações ordenadas
O sistema SHALL permitir várias saídas por etapa, cada uma com condição e destino, em ordem definida pelo usuário, com no máximo uma saída "caso contrário", que deve ser a última (RN-S14, RN-S15).

#### Scenario: Caso contrário fora do fim
- **WHEN** a saída "caso contrário" não é a última da lista
- **THEN** a resposta é 400

### Requirement: Grafo sem laços
O sistema SHALL aceitar ramos que se juntam numa etapa comum e SHALL recusar ao salvar qualquer ligação que crie ciclo, etapa inalcançável a partir da etapa inicial ou mais de uma etapa inicial (RN-S16).

#### Scenario: Laço
- **WHEN** o usuário liga "Plano" de volta para "Pesquisa"
- **THEN** a resposta é 400 citando as etapas do ciclo

#### Scenario: Junção de ramos
- **WHEN** os ramos "Plano" e "Registrar ideia" levam ambos a "Resumo"
- **THEN** o fluxo é aceito

### Requirement: Repetição por item
O sistema SHALL permitir marcar uma etapa para repetir para cada item de um campo do tipo lista de uma etapa anterior, com máximo de itens (padrão da instância), e indicar até qual etapa seguinte o bloco de repetição vai (RN-S17 a RN-S19).

#### Scenario: Fonte que não é lista
- **WHEN** a repetição aponta para um campo do tipo número
- **THEN** a resposta é 400

### Requirement: Etapa opcional e política de nova tentativa
O sistema SHALL permitir marcar etapas como opcionais (RN-S10) e definir por etapa o número máximo de novas tentativas para falhas temporárias (0 a 10, padrão da instância).

#### Scenario: Etapa opcional
- **WHEN** o usuário marca "Registrar ideia" como opcional
- **THEN** a definição salva indica a etapa como opcional

### Requirement: Declaração de gatilhos
O sistema SHALL aceitar gatilhos dos tipos intervalo (com janela de horário e dias opcionais), horários fixos (com dias da semana ou do mês), data única, expressão cron, manual e encadeado (automação de origem e condição opcional), cada um com data de início, data de fim, número máximo de execuções e fuso opcional diferente do da instância (RN-G01, RN-G04).

#### Scenario: Intervalo abaixo do mínimo
- **WHEN** o usuário define intervalo de 2 minutos com mínimo configurado em 5
- **THEN** a resposta é 400 citando o mínimo (RN-G03)

#### Scenario: Cron inválido
- **WHEN** o usuário informa a expressão `99 * * * *`
- **THEN** a resposta é 400

#### Scenario: Data única no passado
- **WHEN** o usuário define data única já passada
- **THEN** a resposta é 400

### Requirement: Encadeamento sem ciclos entre automações
O sistema SHALL recusar ao salvar qualquer gatilho encadeado que forme ciclo entre automações, direto ou indireto (RN-S11).

#### Scenario: Ciclo indireto
- **WHEN** A dispara B, B dispara C e o usuário faz C disparar A
- **THEN** a resposta é 400 citando A → B → C → A
