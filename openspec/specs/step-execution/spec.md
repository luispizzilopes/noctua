# step-execution Specification

## Purpose
Define como uma etapa é executada com segurança pelo Claude Code: preparo do espaço de trabalho, instrução final, permissões efetivas, acompanhamento ao vivo, retorno estruturado, artefatos e tratamento de falhas.

## Requirements

### Requirement: Pasta temporária para etapas sem espaço
O sistema SHALL executar etapas sem espaço de trabalho numa pasta temporária exclusiva da execução, apagada quando a execução chega a estado final, depois que os artefatos forem copiados para a área de artefatos da execução (RN-P03).

#### Scenario: Pesquisa sem espaço
- **WHEN** uma etapa de pesquisa sem espaço gera `relatorio.md`
- **THEN** o arquivo fica disponível como artefato da execução e a pasta temporária não existe mais após o fim da execução

### Requirement: Escopo restrito ao espaço de trabalho
O sistema SHALL iniciar o Claude Code no espaço de trabalho atribuído à etapa e SHALL não liberar leitura nem escrita fora dele, salvo em modo sem restrições (RN-P01).

#### Scenario: Leitura fora do espaço
- **WHEN** o Claude tenta ler `~/.ssh/id_rsa` numa etapa restrita ao espaço `kerdos`
- **THEN** a leitura é negada e aparece em "ações bloqueadas"

### Requirement: Branch própria em repositórios
O sistema SHALL, antes da primeira etapa que escreve num repositório, criar a partir da branch base a branch `noctua/<automação>/<data>` (com sufixo `-<item>` em repetição e sufixo numérico em colisão) e mantê-la para as etapas seguintes da mesma execução (RN-P06, RN-S21).

#### Scenario: Branch já existente
- **WHEN** a branch `noctua/novas-features/2026-12-16-0100` já existe
- **THEN** a execução usa `noctua/novas-features/2026-12-16-0100-2`

### Requirement: Repositório com alterações locais
O sistema SHALL verificar se o repositório tem alterações não salvas antes de começar e, havendo, nunca mexer nelas: com a política "cópia isolada" trabalha numa cópia de trabalho separada, e com "falhar com aviso" a etapa falha com erro de configuração explicando o motivo (RN-P07).

#### Scenario: Cópia isolada
- **WHEN** o repositório `kerdos` tem arquivos modificados e a política é "cópia isolada"
- **THEN** a etapa roda numa cópia de trabalho separada da branch base e os arquivos modificados do usuário continuam intactos

### Requirement: Instrução final
O sistema SHALL substituir na instrução as variáveis da automação (com valores da execução), `{item}`, `{etapas.<chave>.<campo>}` das etapas anteriores, `{execucao.data}` e `{execucao.hora}` no fuso da automação, e `{segredos.NOME}`; SHALL anexar os arquivos de contexto da etapa e o contrato de retorno; e SHALL tratar referência inexistente como erro de configuração (RN-A03, RN-S02, RN-S03, RN-P10).

#### Scenario: Referência a etapa anterior
- **WHEN** a instrução do Plano contém `{etapas.pesquisa.resumo}`
- **THEN** o Claude recebe o resumo retornado pela etapa Pesquisa da mesma execução

#### Scenario: Segredo nunca registrado
- **WHEN** a instrução usa `{segredos.SHEETS_TOKEN}`
- **THEN** o Claude recebe o valor, mas a instrução gravada no log mostra `••••`

### Requirement: Permissões efetivas
O sistema SHALL liberar para o Claude Code apenas as ferramentas correspondentes às permissões da etapa — leitura no espaço; escrita e exclusão quando liberadas; busca web limitada à lista de sites quando houver; somente os comandos listados; somente as integrações MCP liberadas — e negar explicitamente as demais (RN-P01 a RN-P03).

#### Scenario: Comando fora da lista
- **WHEN** a etapa libera apenas `dotnet test` e `git` e o Claude tenta `npm install`
- **THEN** o comando é negado e registrado em "ações bloqueadas"

### Requirement: Ações bloqueadas
O sistema SHALL registrar no log e listar no resultado da etapa cada ação negada por permissão, com ferramenta e alvo, e emitir um evento de ação bloqueada para notificação, sem por si só falhar a etapa (RN-P05).

#### Scenario: Etapa conclui com bloqueio
- **WHEN** o Claude conclui a etapa depois de ter uma busca web negada
- **THEN** o resultado tem status de sucesso e a lista "ações bloqueadas" contém a busca

### Requirement: Selo de execução sem restrições
O sistema SHALL marcar com selo de alerta toda execução em que alguma etapa rodou em modo sem restrições (RN-P04).

#### Scenario: Execução com etapa sem restrições
- **WHEN** uma etapa em modo sem restrições é executada
- **THEN** a execução e seu resultado carregam o selo "sem restrições"

### Requirement: Envio e PR sem tocar na branch base
O sistema SHALL, quando a etapa tem a permissão "enviar código e abrir PR" e há commits na branch da execução, enviar somente essa branch e abrir um PR para a branch base; o Claude Code não recebe permissão de envio, nenhum envio é feito para a branch base e nenhum merge é feito (RN-P06, RN-P08).

#### Scenario: PR aberto
- **WHEN** a etapa de código termina com commits na branch da execução
- **THEN** o Noctua envia a branch, abre o PR e o link aparece nos artefatos

#### Scenario: Sem permissão de envio
- **WHEN** a etapa não tem a permissão de envio
- **THEN** os commits ficam só na branch local e o resultado informa a branch

### Requirement: Retorno padronizado
O sistema SHALL registrar ao fim de cada etapa: status, resumo de até 280 caracteres, conteúdo completo, artefatos (arquivos criados e alterados, links, branch, PR) e os campos definidos pelo usuário (RN-S12).

#### Scenario: Resumo longo
- **WHEN** o resumo devolvido pelo Claude tem 500 caracteres
- **THEN** o resumo registrado é cortado em 280 caracteres com reticências e o texto completo fica no conteúdo

### Requirement: Validação dos campos de retorno
O sistema SHALL pedir ao Claude os campos definidos e validar tipo e faixa; retorno fora do formato gera até 2 novas tentativas informando o erro, e persistindo a etapa falha com "retorno inválido" (RN-S13).

#### Scenario: Campo fora da faixa
- **WHEN** a etapa define `relevancia: 0–10` e o Claude devolve 15 em todas as tentativas
- **THEN** a etapa falha com tipo "retorno inválido" após 3 tentativas ao todo

### Requirement: Acompanhamento ao vivo e log completo
O sistema SHALL gravar cada evento da etapa (ferramentas usadas, arquivos lidos e alterados, comandos, textos, bloqueios, consumo) no log da execução com segredos mascarados e SHALL transmiti-los à interface conectada enquanto acontecem (RN-E01, RN-E09).

#### Scenario: Interface aberta durante a etapa
- **WHEN** o usuário acompanha a execução e o Claude roda `dotnet test`
- **THEN** a interface recebe o evento do comando em tempo real e o mesmo evento fica no log

#### Scenario: Consulta do log depois
- **WHEN** o usuário abre o log de uma execução terminada
- **THEN** recebe os eventos em ordem, paginados

### Requirement: Tempo máximo da etapa
O sistema SHALL interromper a etapa que ultrapassar seu tempo máximo (padrão 30 min; 90 min para Código) e tratá-la como falha "tempo esgotado" (RN-E05).

#### Scenario: Etapa travada
- **WHEN** uma etapa de pesquisa passa de 30 min
- **THEN** o processo é encerrado e a etapa falha com "tempo esgotado"

### Requirement: Novas tentativas para falhas temporárias
O sistema SHALL repetir a etapa em falhas temporárias com espera crescente (1, 2, 4, 8… minutos, no máximo 30) até o máximo configurado da etapa (padrão 3), e SHALL não repetir falhas de configuração; esgotadas as tentativas, a etapa falha (RN-E06).

#### Scenario: Rede instável
- **WHEN** a primeira tentativa falha por rede
- **THEN** a execução fica Aguardando por 1 minuto e volta à fila para a segunda tentativa

#### Scenario: Falha de configuração
- **WHEN** a etapa falha porque o Claude Code não está autenticado
- **THEN** a etapa falha imediatamente, sem nova tentativa

### Requirement: Limite de uso da conta
O sistema SHALL, quando o Claude Code informar limite de uso atingido e o perfil não tiver reserva utilizável, pausar a fila inteira até o horário de liberação, emitir evento de limite atingido e tratar a etapa como falha temporária sujeita a nova tentativa após a liberação (RN-L04).

#### Scenario: Limite às 14:00 com liberação às 15:00
- **WHEN** uma etapa recebe limite de uso às 14:00 com liberação às 15:00
- **THEN** nenhuma execução começa antes de 15:00 e a etapa é tentada de novo depois disso

### Requirement: Modelo efetivo e consumo
O sistema SHALL resolver o perfil pela precedência etapa → automação → padrão, trocar para o reserva quando o principal estiver indisponível ou limitado, e registrar por etapa o modelo efetivamente usado, a troca (quando houver), a duração, os tokens e, com chave de API, o custo estimado (RN-M02, RN-M04, RN-M06).

#### Scenario: Troca para o reserva
- **WHEN** o modelo principal está indisponível e o perfil tem reserva
- **THEN** a etapa roda com o reserva, registra a troca e emite evento de modelo trocado
