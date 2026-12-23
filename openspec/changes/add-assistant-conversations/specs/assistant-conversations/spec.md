## Purpose

Guarda as conversas com o assistente de automações, liga cada conversa à automação de que se trata e garante que uma proposta aplicada (criar ou editar) nunca seja aplicada de novo.

## ADDED Requirements

### Requirement: Conversas gravadas
O sistema SHALL gravar cada conversa com o assistente (mensagens, respostas tipadas, propostas, caminhos já validados e estado de cada proposta) no banco local, listar as conversas da mais recente para a mais antiga, abrir uma conversa com todo o conteúdo, renomear e excluir (RN-I14).

#### Scenario: Retomar depois de fechar
- **WHEN** o usuário conversa, fecha a aba e abre a conversa pela lista
- **THEN** todas as mensagens, perguntas, pedidos de caminho e propostas aparecem como estavam

#### Scenario: Título automático
- **WHEN** a primeira mensagem de uma conversa é enviada
- **THEN** a conversa ganha um título curto a partir dela, que o usuário pode renomear

#### Scenario: Excluir conversa
- **WHEN** o usuário exclui uma conversa
- **THEN** ela some da lista e as automações criadas ou editadas por ela permanecem

#### Scenario: Resposta cancelada ou com erro
- **WHEN** o usuário cancela a resposta ou ela falha
- **THEN** a mensagem enviada não fica gravada na conversa

### Requirement: Alvo da conversa deduzido
O sistema SHALL deduzir, a partir do que a pessoa diz, se a conversa cria uma automação nova ou edita uma existente, sem exigir que ela escolha: o Claude SHALL receber a lista das automações existentes (nome e descrição) e identificar a automação-alvo quando o pedido for mudar uma delas, e SHALL perguntar quando houver dúvida; o alvo identificado SHALL ser gravado na conversa, exibido no topo e carregado como está hoje a cada mensagem seguinte (RN-I10, RN-I15).

#### Scenario: Pedido de edição
- **WHEN** o usuário diz "mude o horário do Preço do MacBook para 8h" numa conversa nova
- **THEN** a conversa passa a ter essa automação como alvo, mostra "Editando: Preço do MacBook" e a proposta é feita sobre a automação atual

#### Scenario: Pedido de criação
- **WHEN** o usuário descreve uma automação que não existe
- **THEN** a conversa continua sem alvo e a proposta é de criação

#### Scenario: Mais de uma candidata
- **WHEN** o pedido cabe em duas automações de nomes parecidos
- **THEN** o Claude pergunta qual delas, com os nomes como sugestões, e nada é definido até a resposta

#### Scenario: Nome inexistente
- **WHEN** o Claude indica como alvo um nome que não está na lista
- **THEN** o servidor o devolve ao Claude para corrigir e nenhum alvo é gravado

#### Scenario: Atalho no editor
- **WHEN** o usuário clica em "Editar com Claude" dentro de uma automação
- **THEN** a conversa nasce com essa automação como alvo, sem precisar ser deduzida

#### Scenario: Alvo não muda depois de definido
- **WHEN** a conversa já tem alvo
- **THEN** ele não muda; para outra automação o usuário inicia uma nova conversa

#### Scenario: Criação vira edição
- **WHEN** uma proposta de criação é aplicada
- **THEN** a automação criada passa a ser o alvo da conversa e as próximas propostas dela são edições

#### Scenario: Propostas antes do alvo
- **WHEN** o alvo é identificado e havia uma proposta de criação pendente
- **THEN** essa proposta fica "Substituída", porque foi feita sem o alvo

#### Scenario: Alvo excluído
- **WHEN** a automação-alvo foi excluída
- **THEN** a conversa continua legível, avisa que o alvo não existe e recusa novas mensagens e aplicações

### Requirement: Estado da proposta
O sistema SHALL guardar o estado de cada proposta como pendente, aplicada, descartada ou substituída; quando uma nova proposta chega, a anterior pendente SHALL virar substituída, e só a proposta pendente mais recente pode ser aplicada (RN-I16).

#### Scenario: Pedir ajuste
- **WHEN** o usuário pede um ajuste e o Claude devolve nova proposta
- **THEN** a proposta anterior fica "Substituída" e só a nova pode ser aplicada

#### Scenario: Descartar
- **WHEN** o usuário descarta uma proposta pendente
- **THEN** ela fica "Descartada" e nada é criado nem alterado

### Requirement: Aplicação única
O sistema SHALL aplicar cada proposta no máximo uma vez: confirmar SHALL ser atômico, de modo que reabrir a conversa, atualizar a tela, clicar duas vezes, usar duas abas ou repetir a requisição não crie nem edite a automação de novo; a proposta aplicada SHALL ficar marcada como aplicada, com data e link da automação, e SHALL NOT voltar a ser aplicável (RN-I17).

#### Scenario: Reabrir a conversa
- **WHEN** o usuário reabre uma conversa cuja proposta já foi aplicada
- **THEN** a proposta aparece como "Aplicada", com link para a automação, e sem o botão de criar ou aplicar

#### Scenario: Confirmar duas vezes
- **WHEN** duas confirmações da mesma proposta chegam ao mesmo tempo
- **THEN** uma aplica e a outra recebe 409 informando que já foi aplicada, e existe uma única automação ou uma única nova versão

#### Scenario: Repetir a requisição
- **WHEN** a confirmação de uma proposta já aplicada é enviada de novo
- **THEN** a resposta é 409 com a automação já afetada e nada é alterado

#### Scenario: Falha ao aplicar
- **WHEN** a aplicação falha (caminho sumiu, nome em conflito sem novo nome)
- **THEN** nada é criado, a proposta continua pendente e pode ser confirmada de novo

#### Scenario: Nova mudança depois de aplicar
- **WHEN** a proposta foi aplicada e o usuário pede outra mudança na mesma conversa
- **THEN** o Claude devolve uma nova proposta, de edição da automação-alvo, que também é aplicada uma única vez

### Requirement: Limites e privacidade da conversa gravada
O sistema SHALL manter os limites de mensagens e de tamanho da conversa (RN-I01), oferecer "Nova conversa" ao atingi-los, guardar as conversas apenas na instância local e nunca gravar valores de segredo (RN-I18).

#### Scenario: Limite atingido
- **WHEN** a conversa gravada chega ao limite
- **THEN** novas mensagens são recusadas com 400 pedindo nova conversa e o histórico continua consultável
