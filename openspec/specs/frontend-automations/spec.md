# frontend-automations Specification

## Purpose
Gerencia automações pela interface: lista, ciclo de vida, edição de dados, gatilhos, destino, notificações, versões e portabilidade.

## Requirements

### Requirement: Lista de automações
O sistema SHALL listar automações com estado, gatilhos, próxima execução, destino e etiquetas, com filtros e busca, e permitir ativar, pausar, retomar, duplicar, arquivar, desarquivar e excluir (RN-A01 a RN-A07, RN-A11).

#### Scenario: Ativar com pendência
- **WHEN** o usuário ativa uma automação que falha na validação
- **THEN** a lista dos problemas devolvida pela API é exibida e a automação continua inativa

#### Scenario: Excluir
- **WHEN** o usuário exclui uma automação
- **THEN** a interface pede confirmação e pergunta se mantém histórico e tarefas

### Requirement: Criação
O sistema SHALL permitir criar do zero, de um modelo pronto ou duplicando, com nome, descrição, etiquetas, variáveis, perfil de modelo e espaço de trabalho (RN-A02 a RN-A04).

#### Scenario: Partir de modelo
- **WHEN** o usuário escolhe o modelo "Pesquisa → Plano → PR"
- **THEN** o editor abre com as etapas do modelo para ajuste antes de salvar

### Requirement: Gatilhos
O sistema SHALL permitir configurar gatilhos (horário recorrente, execução manual, encadeado), vigência, política de execuções perdidas, sobreposição e prioridade, e mostrar as próximas 5 ocorrências calculadas pela API (RN-G01 a RN-G07).

#### Scenario: Próximas ocorrências
- **WHEN** o usuário altera a recorrência
- **THEN** as próximas 5 execuções são atualizadas na aba

### Requirement: Destino e notificações da automação
O sistema SHALL permitir escolher quadro ou lista de destino, modo de criação de tarefa, coluna de entrada por estado e quais tipos de notificação a automação gera, sem permitir desligar os de prioridade alta (RN-K03, RN-K08, RN-N06), e silenciar a automação por período (RN-N09).

#### Scenario: Desligar prioridade alta
- **WHEN** o usuário tenta desligar "Execução falhou"
- **THEN** a opção não pode ser desligada e a interface oferece apenas silenciar

### Requirement: Versões
O sistema SHALL listar versões, mostrar as diferenças entre duas e restaurar uma anterior, que passa a valer na próxima execução (RN-A08 a RN-A10).

#### Scenario: Restaurar
- **WHEN** o usuário restaura a versão 3
- **THEN** é criada uma nova versão com o conteúdo da 3 e a lista é atualizada

### Requirement: Importar e exportar
O sistema SHALL exportar automações, perfis e quadros como `.noctua.json` e importar com um resumo antes de confirmar (etapas, instruções, permissões, comandos e sites), conflito de nome (copiar ou substituir) e resolução das pendências (RN-A12 a RN-A16).

#### Scenario: Arquivo de formato mais novo
- **WHEN** o usuário importa um arquivo de versão de formato maior que a suportada
- **THEN** a interface mostra o aviso da API e nada é importado

#### Scenario: Pendências
- **WHEN** a importação deixa um espaço de trabalho e um segredo pendentes
- **THEN** a automação aparece com as pendências e só ativa depois de resolvidas

### Requirement: Edição segura
O sistema SHALL avisar sobre alterações não salvas ao sair do editor e exibir os erros de validação por campo.

#### Scenario: Sair sem salvar
- **WHEN** o usuário navega para outra rota com alterações pendentes
- **THEN** a interface pede confirmação
