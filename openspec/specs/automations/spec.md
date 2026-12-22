# automations Specification

## Purpose
Define o ciclo de vida de uma automação — cadastro, estados, ativação, versionamento, duplicação, modelos prontos e exclusão — independentemente de como ela é agendada ou executada.

## Requirements

### Requirement: Cadastro de automação
O sistema SHALL permitir criar uma automação com nome único na instância, descrição opcional, etiquetas livres, variáveis, perfil de modelo opcional, destino padrão, uma ou mais etapas e um ou mais gatilhos; toda automação nova nasce como Rascunho (RN-A01, RN-A04).

#### Scenario: Nome repetido
- **WHEN** o usuário cria uma automação com nome igual ao de outra, ignorando maiúsculas e espaços nas pontas
- **THEN** a resposta é 409

#### Scenario: Rascunho incompleto
- **WHEN** o usuário salva uma automação sem gatilho
- **THEN** ela é salva como Rascunho e a resposta lista o que falta para ativar

### Requirement: Variáveis da automação
O sistema SHALL permitir definir variáveis com nome `[a-z][a-z0-9_]*`, valor padrão e descrição, usáveis como `{nome}` nas instruções de qualquer etapa (RN-A03).

#### Scenario: Variável não definida na instrução
- **WHEN** uma instrução usa `{produto}` e a automação não define essa variável
- **THEN** a automação pode ser salva como Rascunho, mas a ativação é recusada citando a variável

### Requirement: Configurações de comportamento
O sistema SHALL guardar por automação: modo de criação de tarefas (uma por execução — padrão, uma por etapa, uma por item, só em exceções), coluna de entrada por estado da execução quando o destino for quadro, política de horários perdidos (ignorar, executar uma vez — padrão, executar todas), política de sobreposição (pular — padrão, enfileirar, cancelar a anterior), prioridade (alta, normal — padrão, baixa), prazo de aprovação (padrão da instância), máximo de execuções por dia e custo máximo por mês opcionais, e se "Concluída sem ação" gera tarefa (desligado por padrão).

#### Scenario: Valores padrão
- **WHEN** o usuário cria uma automação sem informar essas configurações
- **THEN** ela recebe os padrões listados

#### Scenario: Coluna de outro quadro
- **WHEN** o usuário define como coluna de entrada uma coluna que não pertence ao quadro de destino
- **THEN** a resposta é 400

### Requirement: Estados da automação
O sistema SHALL manter cada automação em um dos estados Rascunho, Ativa, Pausada, Suspensa por erro ou Arquivada, e somente automações Ativas podem ter gatilhos disparados.

#### Scenario: Pausar automação ativa
- **WHEN** o usuário pausa uma automação ativa
- **THEN** ela fica Pausada, mantém configuração e histórico, e seus gatilhos deixam de disparar

#### Scenario: Arquivar
- **WHEN** o usuário arquiva uma automação
- **THEN** ela fica somente para consulta do histórico e não pode ser editada até ser restaurada para Rascunho

### Requirement: Validação de ativação
O sistema SHALL ativar uma automação (a partir de Rascunho, Pausada ou Suspensa por erro) somente se: todas as etapas tiverem instrução, todos os espaços de trabalho existirem e estiverem disponíveis, o Claude Code estiver disponível, os modelos não tiverem falhado no último teste, o destino e as colunas existirem, todas as variáveis e segredos referenciados existirem, o grafo for válido e os gatilhos forem coerentes; qualquer falha impede a ativação e lista todos os motivos (RN-A05).

#### Scenario: Espaço de trabalho removido
- **WHEN** o usuário ativa uma automação cuja etapa usa um espaço indisponível
- **THEN** a ativação é recusada com o motivo "espaço de trabalho indisponível" citando a etapa

#### Scenario: Ativação válida
- **WHEN** todas as condições são atendidas
- **THEN** a automação passa a Ativa e é registrada a versão 1 (ou a próxima versão)

### Requirement: Versionamento
O sistema SHALL gerar uma nova versão numerada, com cópia completa da definição, a cada alteração salva em uma automação que já foi ativada alguma vez; versões são imutáveis (RN-A08).

#### Scenario: Edição de automação ativa
- **WHEN** o usuário altera a instrução de uma etapa de uma automação ativa na versão 3
- **THEN** é criada a versão 4 e a automação continua Ativa

#### Scenario: Edição de rascunho nunca ativado
- **WHEN** o usuário altera um Rascunho que nunca foi ativado
- **THEN** nenhuma versão é criada

### Requirement: Diferenças e restauração de versões
O sistema SHALL listar as versões com data e mostrar as diferenças entre duas versões por campo (automação, etapas, ligações e gatilhos adicionados, removidos ou alterados), e SHALL permitir restaurar uma versão anterior, o que gera uma nova versão com o conteúdo restaurado (RN-A10).

#### Scenario: Restaurar versão 2
- **WHEN** a automação está na versão 5 e o usuário restaura a versão 2
- **THEN** é criada a versão 6 com conteúdo idêntico à versão 2

### Requirement: Duplicar e partir de modelo
O sistema SHALL permitir duplicar uma automação (cópia em Rascunho com nome "<nome> (cópia)" e sem histórico) e criar a partir dos modelos prontos "Pesquisa diária", "Pesquisa → Plano → PR" e "Atualizar planilha" (RN-A02).

#### Scenario: Partir de modelo
- **WHEN** o usuário cria a partir de "Pesquisa → Plano → PR"
- **THEN** é criado um Rascunho com as três etapas e ligações do modelo, com espaço de trabalho e destino pendentes

### Requirement: Exclusão com escolha sobre o histórico
O sistema SHALL exigir confirmação explícita para excluir uma automação e perguntar se o histórico de execuções e as tarefas geradas devem ser mantidos; mantidos, eles continuam consultáveis com o nome da automação excluída (RN-A11). Automação com execução em andamento não pode ser excluída.

#### Scenario: Excluir mantendo histórico
- **WHEN** o usuário exclui confirmando e escolhe manter o histórico
- **THEN** a automação some das listagens, mas execuções e tarefas continuam visíveis com o nome original

#### Scenario: Excluir sem confirmação
- **WHEN** a exclusão é pedida sem o campo de confirmação
- **THEN** a resposta é 400

### Requirement: Listagem e filtros
O sistema SHALL listar automações com paginação e filtros por estado, etiqueta e texto no nome.

#### Scenario: Filtrar por etiqueta
- **WHEN** o usuário filtra pela etiqueta "kerdos"
- **THEN** apenas automações com essa etiqueta são devolvidas
