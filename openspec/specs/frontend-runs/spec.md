# frontend-runs Specification

## Purpose
Acompanhamento das execuções: histórico, detalhe por etapa, log ao vivo e ações do usuário sobre a execução.

## Requirements

### Requirement: Histórico de execuções
O sistema SHALL listar execuções com paginação e filtros por automação, estado, período e etiqueta, com estado e horários, atualizada ao vivo (RN-E09, RN-E10).

#### Scenario: Execução muda de estado
- **WHEN** o hub informa `RunStateChanged`
- **THEN** a linha correspondente atualiza o estado sem recarregar a página

### Requirement: Detalhe e linha do tempo
O sistema SHALL mostrar, para cada execução, gatilho, versão da automação, horários, retorno de cada etapa, artefatos (links, arquivos, PR) e resultado final (RN-E02, RN-E09).

#### Scenario: Etapa com retorno
- **WHEN** o usuário abre uma execução concluída
- **THEN** cada etapa mostra seu resumo e o resultado final lista os artefatos

### Requirement: Log ao vivo
O sistema SHALL exibir o log da execução em andamento em tempo real (buscas, arquivos, comandos), com rolagem automática que pausa quando o usuário rola para cima, e carregar o log completo de execuções terminadas, sem exibir segredos (RN-E01, RN-P07).

#### Scenario: Log chegando
- **WHEN** chegam eventos `RunLogAppended` da execução aberta
- **THEN** as linhas aparecem no fim do log

#### Scenario: Log muito grande
- **WHEN** o log passa do limite de linhas exibidas
- **THEN** a interface mantém só as mais recentes e oferece carregar o restante

### Requirement: Ações sobre a execução
O sistema SHALL permitir executar agora, executar teste, cancelar, reexecutar do início ou da etapa que falhou, e aprovar ou rejeitar com justificativa, desabilitando as ações que o estado não permite (RN-A06, RN-E04, RN-E08).

#### Scenario: Rejeitar
- **WHEN** o usuário rejeita uma aprovação pendente informando o motivo
- **THEN** a execução segue o caminho de rejeição e a tela atualiza

#### Scenario: Cancelar
- **WHEN** o usuário cancela uma execução em andamento
- **THEN** a interface pede confirmação e depois mostra o estado cancelado com as alterações parciais

### Requirement: Fila
O sistema SHALL mostrar a fila com execuções em andamento e aguardando.

#### Scenario: Duas execuções na fila
- **WHEN** há uma rodando e uma aguardando
- **THEN** a fila lista ambas na ordem de execução
