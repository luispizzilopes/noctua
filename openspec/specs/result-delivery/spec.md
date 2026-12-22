# result-delivery Specification

## Purpose
Garante que o resultado de cada execução chegue ao usuário como tarefa no Kanban ou na TODO list escolhidos, no modo configurado, sem duplicatas e com atalhos para agir a partir da tarefa.

## Requirements

### Requirement: Resultado final da execução
O sistema SHALL montar, quando a execução chega a estado final, um resultado final com: estado e motivo, resumo de cada etapa executada, artefatos (arquivos, links, branches, PRs), duração total, modelos usados por etapa, consumo total, ações bloqueadas, itens não processados e marcações "teste", "atrasada" e "sem restrições" (RN-E02).

#### Scenario: Consulta do resultado
- **WHEN** o usuário abre o resultado de uma execução concluída de "Pesquisa → Plano → PR"
- **THEN** vê o resumo das três etapas, o link do PR, a duração, os modelos e o consumo total

### Requirement: Destino da tarefa
O sistema SHALL entregar as tarefas no destino padrão da automação, ou no destino próprio da etapa quando ela definir um (RN-E03, RN-K03).

#### Scenario: Etapa com destino próprio
- **WHEN** a automação aponta para o quadro "Kerdos" e a etapa "Registrar ideia" aponta para a lista "Ideias"
- **THEN** a tarefa gerada por "Registrar ideia" vai para "Ideias"

### Requirement: Modo uma por execução
O sistema SHALL, no modo "uma por execução" (padrão), criar uma única tarefa quando a execução começa e atualizar seu conteúdo e estado conforme as etapas avançam, até o resultado final.

#### Scenario: Execução avança
- **WHEN** a etapa Pesquisa conclui numa execução com modo "uma por execução"
- **THEN** a mesma tarefa é atualizada com o resumo da Pesquisa, sem criar outra

### Requirement: Modos por etapa, por item e só em exceções
O sistema SHALL, no modo "uma por etapa", criar uma tarefa por etapa concluída; no modo "uma por item encontrado", criar uma tarefa por item do campo de lista configurado (ou da lista da repetição, quando houver); e no modo "só em exceções", criar tarefa apenas em falha, aprovação pendente ou ação bloqueada.

#### Scenario: Só em exceções com sucesso
- **WHEN** a automação "Atualizar planilha" no modo "só em exceções" conclui sem bloqueios
- **THEN** nenhuma tarefa é criada

#### Scenario: Uma por item
- **WHEN** a Pesquisa retorna 3 features no modo "uma por item encontrado"
- **THEN** são criadas 3 tarefas, uma por feature

### Requirement: Execuções que não geram tarefa
O sistema SHALL não criar tarefa para execuções Puladas e SHALL criar tarefa para "Concluída sem ação" somente quando a opção estiver ligada na automação (RN-K05).

#### Scenario: Sem ação com opção desligada
- **WHEN** uma execução termina "Concluída sem ação" e a opção está desligada
- **THEN** nenhuma tarefa é criada e o resultado fica apenas no histórico

### Requirement: Aprovação sempre vira tarefa
O sistema SHALL criar (ou atualizar, no modo uma por execução) uma tarefa para toda aprovação pendente, em qualquer modo, com as ações aprovar e rejeitar disponíveis diretamente nela (RN-K06).

#### Scenario: Aprovação no modo só em exceções
- **WHEN** uma execução no modo "só em exceções" pede aprovação
- **THEN** uma tarefa com as ações aprovar e rejeitar é criada

### Requirement: Conteúdo da tarefa
O sistema SHALL preencher cada tarefa com título, resumo, estado da execução, etiquetas da automação, data, artefatos e vínculo com a execução e a automação; tarefas de execuções de teste levam a marcação "teste" (RN-K07).

#### Scenario: Tarefa com PR
- **WHEN** a execução abriu o PR #42
- **THEN** a tarefa traz o link do PR nos artefatos e o link para o detalhe da execução

### Requirement: Coluna de entrada por estado
O sistema SHALL colocar o cartão na coluna configurada para o estado da execução (ex.: sucesso → "Para revisar", falha → "Problemas", aguardando aprovação → "Decidir"); sem configuração para o estado, usa a primeira coluna do quadro (RN-K08). Em TODO lists, o item é criado pendente.

#### Scenario: Falha
- **WHEN** a execução falha e a automação mapeia falha para "Problemas"
- **THEN** o cartão é criado ou movido para "Problemas"

### Requirement: Movimento automático até o usuário mexer
O sistema SHALL, no modo "uma por execução", mover o cartão entre colunas conforme o estado muda enquanto o usuário não o tiver movido; depois que o usuário mover o cartão, o sistema SHALL atualizar apenas o conteúdo, nunca a coluna (RN-K09).

#### Scenario: Usuário moveu antes do fim
- **WHEN** o usuário move o cartão de "Decidir" para "Em análise" e depois a execução conclui
- **THEN** o conteúdo do cartão é atualizado e ele permanece em "Em análise"

### Requirement: Deduplicação de tarefas
O sistema SHALL, antes de criar uma tarefa, procurar tarefa não concluída da mesma automação equivalente pelo mesmo PR, mesma URL principal ou mesmo título normalizado (sem acentos, caixa e espaços extras); encontrando, atualiza a existente e anota a recorrência com a data e a execução (RN-K10).

#### Scenario: Mesma feature encontrada de novo
- **WHEN** a pesquisa de hoje encontra "Exportar relatório em PDF" e já existe tarefa pendente com esse título da mesma automação
- **THEN** a tarefa existente é atualizada e ganha a anotação "encontrada de novo em 17/12"

#### Scenario: Tarefa anterior concluída
- **WHEN** a tarefa equivalente já foi concluída ou arquivada
- **THEN** uma nova tarefa é criada

### Requirement: Ações a partir da tarefa
O sistema SHALL permitir, a partir de uma tarefa vinculada, abrir a execução, reexecutar, aprovar ou rejeitar (quando pendente) e disparar outra automação Ativa usando a tarefa como entrada, disponível na instrução como `{tarefa.titulo}`, `{tarefa.resumo}`, `{tarefa.conteudo}` e `{tarefa.links}` (RN-K11).

#### Scenario: Disparar outra automação
- **WHEN** o usuário dispara "Implementar feature" a partir da tarefa "Exportar relatório em PDF"
- **THEN** uma execução manual de "Implementar feature" é admitida com os dados da tarefa nas variáveis `tarefa.*` e a tarefa registra o vínculo com a nova execução

### Requirement: Tarefas preservadas
O sistema SHALL não apagar nem mover tarefas existentes quando a automação for alterada, pausada ou arquivada.

#### Scenario: Automação arquivada
- **WHEN** a automação é arquivada
- **THEN** suas tarefas continuam nos quadros e listas, com o vínculo para o histórico
