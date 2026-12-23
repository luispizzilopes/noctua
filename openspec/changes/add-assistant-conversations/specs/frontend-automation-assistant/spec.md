## MODIFIED Requirements

### Requirement: Entrada pelo botão Criar com Claude
O sistema SHALL oferecer a tela "Assistente" na sidebar (`/assistant`), com o chat e, no cabeçalho, os botões "Histórico" (gaveta lateral direita com as conversas gravadas) e "Nova conversa"; os botões "Criar com Claude" (Automações) e "Editar com Claude" (editor da automação) SHALL abrir essa tela, o primeiro numa conversa nova de criação e o segundo numa conversa ligada à automação; as rotas antigas SHALL redirecionar; o envio SHALL ficar desabilitado, com o motivo, quando o Claude Code não estiver pronto.

#### Scenario: Claude pronto
- **WHEN** o usuário abre o Assistente pela sidebar
- **THEN** a tela mostra o chat em largura total, no estado vazio com campo de texto e exemplos do que pedir

#### Scenario: Editar com Claude
- **WHEN** o usuário clica em "Editar com Claude" na automação "Preço do MacBook"
- **THEN** o Assistente abre numa conversa ligada a ela, com "Editando: Preço do MacBook" no topo

#### Scenario: Link antigo
- **WHEN** o usuário acessa `/automations/assistant` ou `/automations/:id/assistant`
- **THEN** é redirecionado para o Assistente

#### Scenario: Claude indisponível
- **WHEN** o Claude não está instalado ou autenticado
- **THEN** o envio aparece desabilitado explicando o motivo e levando a Configurações

### Requirement: Conversa
O sistema SHALL mostrar a conversa em mensagens, enviar com Enter (Shift+Enter quebra a linha), mostrar que o Claude está respondendo, permitir cancelar a resposta, manter a conversa gravada no servidor e permitir criar, abrir, renomear e excluir conversas pela lista.

#### Scenario: Enviar descrição
- **WHEN** o usuário descreve a automação e envia
- **THEN** a mensagem aparece, o indicador de resposta é exibido e a resposta do Claude entra na conversa

#### Scenario: Voltar mais tarde
- **WHEN** o usuário sai da tela e volta ou recarrega a página
- **THEN** a conversa aparece completa, inclusive perguntas e propostas

#### Scenario: Nova conversa limpa o chat
- **WHEN** o usuário está numa conversa aberta e clica em "Nova conversa"
- **THEN** o chat é esvaziado e volta ao estado inicial, e a primeira mensagem cria outra conversa sem alterar a anterior

#### Scenario: Histórico
- **WHEN** o usuário clica em "Histórico"
- **THEN** uma gaveta abre na lateral direita da tela e lista as conversas (título, alvo e data), de onde ele abre, renomeia ou exclui, e fecha pelo botão de fechar, com Esc ou clicando fora

#### Scenario: Aviso de consumo
- **WHEN** a tela é aberta
- **THEN** ela informa que cada resposta usa o Claude Code da conta do usuário

#### Scenario: Sem escolher o alvo
- **WHEN** o usuário inicia uma conversa nova
- **THEN** não há seletor de alvo: ele só descreve o que quer, e quando o Claude identifica a automação a tela passa a mostrar "Editando: <nome>"

### Requirement: Revisão e criação
O sistema SHALL exibir a proposta com o mesmo resumo da importação (etapas com instruções completas, permissões, comandos, sites, pendências e avisos) e as ações "Pedir ajustes" (volta à conversa), "Descartar" e "Criar rascunho"/"Aplicar alterações"; aplicar SHALL levar ao editor da automação; uma proposta aplicada, descartada ou substituída SHALL aparecer só como histórico, sem ações de aplicar.

#### Scenario: Criar rascunho
- **WHEN** o usuário clica em "Criar rascunho"
- **THEN** a automação é criada como rascunho e o editor dela abre

#### Scenario: Pedir ajustes
- **WHEN** o usuário clica em "Pedir ajustes" e descreve a mudança
- **THEN** a conversa continua e uma nova proposta substitui a anterior, que passa a "Substituída"

#### Scenario: Nome em conflito
- **WHEN** a criação informa que o nome já existe
- **THEN** a tela oferece criar com novo nome sugerido

#### Scenario: Proposta já aplicada
- **WHEN** o usuário reabre uma conversa com proposta aplicada
- **THEN** o cartão mostra "Aplicada em <data>" com link para a automação e nenhum botão de aplicar

#### Scenario: Duplo clique
- **WHEN** o usuário clica duas vezes em "Criar rascunho"
- **THEN** só uma automação é criada e a segunda resposta (409) é tratada mostrando a automação já criada

### Requirement: Erros e limites
O sistema SHALL mostrar em português as falhas da conversa (Claude indisponível, resposta inválida, limite de turnos, alvo excluído) sem perder o que o usuário digitou, e SHALL oferecer "Nova conversa" ao atingir o limite.

#### Scenario: Limite de turnos
- **WHEN** a conversa chega ao limite
- **THEN** a tela avisa e oferece iniciar uma nova conversa

#### Scenario: Alvo excluído
- **WHEN** a automação-alvo da conversa não existe mais
- **THEN** a tela avisa e não oferece aplicar propostas, mantendo o histórico visível
