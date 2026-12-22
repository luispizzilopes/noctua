# claude-code-integration Specification

## Purpose
Define o contrato entre o Noctua e o `claude` CLI do usuário: como uma etapa é invocada, quais eventos são observados, como falhas são classificadas e como o ambiente é reportado, sem tocar em credenciais.

## Requirements

### Requirement: Invocação pelo CLI oficial
O sistema SHALL executar o Claude Code exclusivamente pelo binário `claude` encontrado no PATH (ou caminho configurado), em modo não interativo com saída em stream JSON, no diretório de trabalho da etapa, com o modelo, o esforço, o limite de turnos, as ferramentas permitidas e negadas e as integrações liberadas na invocação.

#### Scenario: Invocação de etapa
- **WHEN** uma etapa é executada com modelo `sonnet`, 20 turnos e ferramentas `Read`, `WebSearch`
- **THEN** o processo é iniciado no diretório da etapa com esses parâmetros e sem nenhuma credencial passada pelo Noctua

### Requirement: Permissões nunca ignoradas fora do modo sem restrições
O sistema SHALL não usar a opção de ignorar permissões do Claude Code, exceto quando a etapa estiver em modo "sem restrições" (RN-P04).

#### Scenario: Etapa comum
- **WHEN** uma etapa sem o modo "sem restrições" é invocada
- **THEN** os argumentos do processo não contêm `--dangerously-skip-permissions`

#### Scenario: Etapa sem restrições
- **WHEN** a etapa está em modo "sem restrições"
- **THEN** a invocação usa a opção e o evento registrado marca a execução com o selo de alerta

### Requirement: Eventos em tempo real
O sistema SHALL converter cada linha do stream em um evento tipado — uso de ferramenta, ferramenta negada, texto, resultado final, consumo ou erro — na ordem em que chegam, ignorando linhas desconhecidas sem interromper a etapa.

#### Scenario: Leitura de arquivo
- **WHEN** o Claude lê `docs/visao.md`
- **THEN** um evento de uso de ferramenta com o nome da ferramenta e o caminho é emitido antes do resultado final

#### Scenario: Linha desconhecida
- **WHEN** o stream contém um tipo de mensagem que o Noctua não conhece
- **THEN** o evento é registrado como bruto e a etapa continua

### Requirement: Ferramenta negada reportada
O sistema SHALL emitir um evento de ação bloqueada sempre que o Claude Code negar uma ferramenta por falta de permissão, com o nome da ferramenta e o alvo (RN-P05).

#### Scenario: Comando não liberado
- **WHEN** o Claude tenta rodar `rm -rf build` sem permissão
- **THEN** um evento de ação bloqueada com ferramenta `Bash` e o comando é emitido

### Requirement: Consumo reportado
O sistema SHALL extrair do resultado final o modelo efetivamente usado, a duração, os tokens de entrada e saída e, quando informado, o custo estimado (RN-M06).

#### Scenario: Resultado com consumo
- **WHEN** o stream termina com resultado contendo uso de tokens e custo
- **THEN** o evento de consumo traz modelo, duração, tokens e custo

### Requirement: Encerramento por tempo máximo ou cancelamento
O sistema SHALL encerrar o processo do Claude Code e todos os processos filhos quando a etapa ultrapassar o tempo máximo ou for cancelada, devolvendo falha do tipo "tempo esgotado" ou "cancelada".

#### Scenario: Tempo esgotado
- **WHEN** a etapa tem tempo máximo de 30 min e o processo continua rodando aos 30 min
- **THEN** o processo e seus filhos são encerrados e a falha é do tipo "tempo esgotado"

### Requirement: Classificação de falhas
O sistema SHALL classificar cada falha do Claude Code como temporária (limite de uso atingido, erro de rede, modelo sobrecarregado ou indisponível) ou de configuração (CLI ausente, não autenticado, modelo inexistente, argumento inválido), e SHALL extrair o horário de liberação quando a falha for limite de uso (RN-E06, RN-L04).

#### Scenario: Limite de uso
- **WHEN** o Claude Code informa que o limite foi atingido e libera às 15:00
- **THEN** a falha é temporária, do tipo "limite de uso", com horário de liberação 15:00 em UTC

#### Scenario: CLI não autenticado
- **WHEN** o Claude Code informa que não há login
- **THEN** a falha é de configuração, com mensagem orientando o usuário a autenticar no próprio Claude Code

### Requirement: Status do ambiente
O sistema SHALL informar se o `claude` foi encontrado, a versão, a forma de acesso em uso (conta do Claude Code ou chave de API, deduzida apenas da existência de `ANTHROPIC_API_KEY` no ambiente) e se uma checagem simples funciona, sem ler arquivos de credenciais (RN-M07).

#### Scenario: CLI ausente
- **WHEN** o `claude` não está no PATH
- **THEN** o status indica "não encontrado" com instrução de instalação e nenhuma automação consegue ser ativada

#### Scenario: Chave de API presente
- **WHEN** `ANTHROPIC_API_KEY` existe no ambiente do processo
- **THEN** o status indica "chave de API" sem exibir nenhuma parte da chave

### Requirement: Modelos aceitos pelo CLI
O sistema SHALL não manter lista fixa de modelos: sugere os apelidos aceitos pela versão instalada do CLI e permite testar qualquer identificador de modelo sob demanda com uma chamada mínima, informando se foi aceito (RN-M03).

#### Scenario: Teste de modelo inexistente
- **WHEN** o usuário testa o modelo `modelo-que-nao-existe`
- **THEN** o resultado é "não aceito" com a mensagem do Claude Code
