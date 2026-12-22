# notifications Specification

## Purpose
Avisa o usuário, dentro do próprio Noctua e opcionalmente pelo sistema operacional da máquina, sobre o que exige atenção nas automações, com controle de ruído por agrupamento, silêncio e preferências.

## Requirements

### Requirement: Tipos e prioridades
O sistema SHALL gerar notificações para os eventos e prioridades: aprovação pendente (alta), execução falhou (alta), automação suspensa por erro (alta), limite de uso atingido (alta), ação bloqueada por permissão (média), modelo indisponível ou trocado pelo reserva (média), execuções perdidas por máquina desligada (média), PR aberto (média), aprovação expirando em 1 h (média), execução concluída (baixa), execução concluída sem ação (baixa) e orçamento atingido (baixa); concluída e concluída sem ação vêm desligadas por padrão e as demais ligadas.

#### Scenario: Execução falha
- **WHEN** uma execução termina Falhou
- **THEN** uma notificação de prioridade alta "Execução falhou" é criada com a automação de origem e atalho para o log

#### Scenario: Concluída com padrão desligado
- **WHEN** uma execução termina Concluída e o usuário não ligou esse tipo
- **THEN** nenhuma notificação é criada

### Requirement: Conteúdo da notificação
O sistema SHALL guardar em cada notificação: tipo, prioridade, título, mensagem curta, automação de origem, data e hora, atalho para o que ela trata e, quando acionável, as ações disponíveis (RN-N02).

#### Scenario: Aprovação pendente
- **WHEN** uma aprovação é pedida
- **THEN** a notificação traz atalho para a execução e as ações aprovar e rejeitar

### Requirement: Central e contador
O sistema SHALL listar as notificações com paginação e filtros por tipo, prioridade, automação e lida/não lida, e informar o número de não lidas (RN-N01, RN-N03).

#### Scenario: Filtro por prioridade
- **WHEN** o usuário filtra por prioridade alta
- **THEN** apenas notificações altas são devolvidas

### Requirement: Marcar como lidas
O sistema SHALL permitir marcar uma notificação como lida ou todas de uma vez, atualizando o contador em todas as telas conectadas (RN-N03).

#### Scenario: Marcar todas
- **WHEN** o usuário marca todas como lidas
- **THEN** o contador vai a zero e as telas conectadas recebem o evento de lidas

### Requirement: Notificações acionáveis
O sistema SHALL permitir executar a ação da notificação diretamente (aprovar, rejeitar, reexecutar, reativar automação, executar agora), aplicando as mesmas regras da ação feita em outra tela; após a ação, ou quando a pendência for resolvida por outro caminho, a notificação fica resolvida (RN-N04).

#### Scenario: Aprovação resolvida pelo cartão
- **WHEN** o usuário aprova pelo cartão do Kanban uma aprovação que também tem notificação
- **THEN** a notificação fica resolvida e não oferece mais as ações

### Requirement: Preferências por automação
O sistema SHALL permitir ligar ou desligar cada tipo de notificação por automação, exceto os de prioridade alta, que só podem ser silenciados (RN-N06).

#### Scenario: Desligar prioridade alta
- **WHEN** o usuário tenta desligar "Execução falhou" numa automação
- **THEN** a resposta é 400 informando que só é possível silenciar

### Requirement: Agrupamento
O sistema SHALL agrupar eventos do mesmo tipo da mesma automação ocorridos em até 1 h da primeira notificação não lida do grupo numa única notificação com contador e data do último evento (RN-N07).

#### Scenario: Três ações bloqueadas
- **WHEN** a mesma automação tem três ações bloqueadas em 20 minutos
- **THEN** existe uma única notificação de ação bloqueada com contador 3

### Requirement: Horário de silêncio
O sistema SHALL registrar normalmente as notificações durante o horário de silêncio, sem alerta na tela nem do sistema operacional, e SHALL criar ao fim do período uma notificação de resumo com o que chegou nele (RN-N08).

#### Scenario: Falha durante a madrugada
- **WHEN** uma execução falha às 03:00 com silêncio das 23:00 às 07:00
- **THEN** a notificação é registrada sem alerta e, às 07:00, um resumo do período é criado

### Requirement: Silenciar automação
O sistema SHALL permitir silenciar uma automação por 1 h, 1 dia ou até reativar; as notificações dela continuam registradas, sem alerta (RN-N09).

#### Scenario: Silêncio de 1 dia
- **WHEN** o usuário silencia "Pesquisa diária" por 1 dia
- **THEN** pelas próximas 24 h as notificações dela entram na central sem alerta

### Requirement: Alertas na tela
O sistema SHALL indicar às telas conectadas que notificações de prioridade alta e média devem aparecer como aviso temporário, e de prioridade baixa não, respeitando silêncio da instância e da automação (RN-N10).

#### Scenario: Média com interface aberta
- **WHEN** um PR é aberto com a interface aberta e fora do silêncio
- **THEN** a tela recebe a notificação marcada para alerta

### Requirement: Alertas do sistema operacional
O sistema SHALL, quando a opção estiver ligada e nenhuma interface estiver conectada, exibir alertas nativos do sistema operacional da própria máquina para prioridade alta e média fora do silêncio, sem enviar nada para fora da máquina (RN-N11).

#### Scenario: Interface fechada
- **WHEN** a opção está ligada, nenhuma aba está conectada e uma aprovação é pedida
- **THEN** um alerta nativo do sistema operacional é exibido com o título da notificação

### Requirement: Resumo diário
O sistema SHALL, quando ligado, gerar no horário configurado um resumo das últimas 24 h com execuções por estado, PRs abertos, aprovações pendentes e consumo, na central e, se configurado, como tarefa no destino escolhido (RN-N12).

#### Scenario: Resumo como tarefa
- **WHEN** o resumo diário está ligado às 08:00 com destino na lista "Pessoal"
- **THEN** às 08:00 surge uma notificação de resumo e um item na lista "Pessoal" com o mesmo conteúdo
