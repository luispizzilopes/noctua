## Purpose

Define a etapa HTTP com polling: uma etapa sem Claude que envia uma requisição inicial opcional e consulta repetidamente um endpoint de status até uma condição de término ser verdadeira, entregando a última resposta como retorno. Funciona só com requisições de saída, sem expor a instância.

## ADDED Requirements

### Requirement: Tipo de ação HTTP com polling
O sistema SHALL oferecer o tipo de ação **HTTP com polling**, que não chama o Claude, reutiliza o modelo de requisição, os segredos, a política de destino e o critério de aceitação da etapa HTTP (RN-H16) e SHALL permitir ativar automações só com etapas HTTP e de polling sem o Claude Code pronto.

#### Scenario: Ativar sem Claude Code
- **WHEN** a instância não tem o Claude Code pronto e o usuário ativa uma automação só com uma etapa de polling válida
- **THEN** a ativação é aceita

### Requirement: Requisição inicial opcional
O sistema SHALL permitir uma requisição inicial opcional, enviada uma única vez, conferida pelo critério de "aceita" da etapa HTTP, e SHALL expor sua resposta apenas à requisição de consulta por `{requisicao.status}`, `{requisicao.cabecalhos.nome}` e `{requisicao.corpo.campo}` e ao histórico, mascarada. A resposta inicial SHALL não entrar no retorno da etapa nem nos marcadores das etapas seguintes (RN-H17).

#### Scenario: Id da requisição inicial na consulta
- **WHEN** a inicial devolve `{"id": "abc"}` e a consulta usa `https://api.exemplo.com/jobs/{requisicao.corpo.id}`
- **THEN** a primeira consulta vai para `https://api.exemplo.com/jobs/abc`

#### Scenario: Sem requisição inicial
- **WHEN** a etapa não define requisição inicial
- **THEN** a primeira consulta é enviada na hora e `{requisicao.*}` fica indisponível, recusado ao salvar se a consulta o usar

#### Scenario: Inicial recusada
- **WHEN** a requisição inicial recebe 403 fora do critério de aceita
- **THEN** a etapa falha e nenhuma consulta é enviada

#### Scenario: Marcador de requisição fora da etapa
- **WHEN** uma etapa seguinte usa `{etapas.espera.requisicao.corpo.id}`
- **THEN** salvar é recusado informando que a resposta inicial não faz parte do retorno

### Requirement: Requisição de consulta
O sistema SHALL enviar a cada consulta a mesma requisição configurada (método, URL, headers, query e body) com os marcadores de qualquer instrução, `{requisicao.*}` e `{segredos.NOME}` resolvidos a cada envio, e SHALL aplicar a cada consulta os limites, o timeout, o mascaramento e a política de destino da etapa HTTP (RN-H18).

#### Scenario: Destino que muda no meio
- **WHEN** o DNS do host passa a resolver para um IP privado entre duas consultas
- **THEN** a consulta seguinte falha por destino não permitido e a etapa falha com erro de configuração

#### Scenario: Segredo na consulta
- **WHEN** a consulta usa `Authorization: Bearer {segredos.API_TOKEN}`
- **THEN** cada consulta envia o valor atual do segredo e o histórico mostra `••••`

### Requirement: Condições de término
O sistema SHALL avaliar cada resposta de consulta na ordem **falha**, **sucesso**, **continuar**: condição de falha verdadeira falha a etapa; condição de sucesso verdadeira conclui; nenhuma verdadeira agenda a próxima consulta. A condição de sucesso SHALL ser obrigatória ao salvar e as condições SHALL usar o status HTTP e campos do corpo JSON, sem pergunta em linguagem natural (RN-H19, RN-S05).

#### Scenario: Conclui no sucesso
- **WHEN** a quarta consulta devolve `{"status": "done"}` e o sucesso é `corpo.status == "done"`
- **THEN** a etapa conclui com o corpo dessa consulta como retorno e `consultas = 4`

#### Scenario: Falha do serviço
- **WHEN** a consulta devolve `{"status": "failed", "erro": "sem cota"}` e a falha é `corpo.status == "failed"`
- **THEN** a etapa falha com o motivo "condição de falha atendida" e o corpo mascarado no detalhe, sem repetir

#### Scenario: Falha vence sucesso
- **WHEN** as duas condições são verdadeiras na mesma resposta
- **THEN** a etapa falha

#### Scenario: Sem condição de sucesso
- **WHEN** o usuário salva a etapa sem condição de sucesso
- **THEN** o rascunho é salvo e a ativação é recusada indicando a etapa

#### Scenario: Condição em linguagem natural
- **WHEN** o usuário tenta usar uma pergunta em linguagem natural como condição
- **THEN** salvar é recusado com 400 informando que o polling aceita só status e campos

#### Scenario: Campo ausente na resposta
- **WHEN** a condição lê `corpo.status` e a resposta não é JSON ou não tem o campo
- **THEN** a condição é falsa e a consulta conta como "sem decisão", sem falhar a etapa

### Requirement: Intervalo e backoff
O sistema SHALL espaçar as consultas pelo intervalo configurado (padrão 30 s, mínimo 5 s, máximo 1 h), medindo a partir do **fim** da consulta anterior, e SHALL permitir backoff fixo (padrão) ou exponencial com fator 2 e teto de 10 min. Uma resposta 429 ou 503 com `Retry-After` SHALL empurrar a próxima consulta para depois desse prazo (RN-H20).

#### Scenario: Intervalo fixo
- **WHEN** o intervalo é 30 s e uma consulta termina às 10:00:07
- **THEN** a próxima consulta é prevista para 10:00:37

#### Scenario: Backoff exponencial
- **WHEN** o intervalo base é 30 s, o backoff é exponencial e as consultas 1, 2 e 3 não decidem
- **THEN** as esperas seguintes são 30 s, 60 s e 120 s, limitadas ao teto de 10 min

#### Scenario: Intervalo abaixo do mínimo
- **WHEN** o usuário configura 2 s
- **THEN** salvar é recusado com 400 informando o mínimo de 5 s

#### Scenario: Retry-After
- **WHEN** a consulta recebe 429 com `Retry-After: 120`
- **THEN** a próxima consulta só acontece depois de 120 s

### Requirement: Prazo e número de consultas
O sistema SHALL encerrar a espera quando passar o prazo total (padrão 1 h, máximo 7 dias, contado do fim da requisição inicial ou do início da etapa) ou quando o número máximo de consultas (padrão 200, máximo 1000) for atingido, aplicando a ação escolhida ao vencer: **expirar** (padrão, execução Expirada) ou **seguir** com resultado marcado "sem resposta" (RN-H21).

#### Scenario: Expirar
- **WHEN** o prazo vence sem a condição de sucesso e a ação é expirar
- **THEN** a execução termina como Expirada, com o motivo "prazo da espera esgotado" e o número de consultas feitas

#### Scenario: Seguir sem resposta
- **WHEN** o número máximo de consultas é atingido e a ação é seguir
- **THEN** a etapa conclui com `sem_resposta = true` e a execução avança conforme as condições das ligações

#### Scenario: Limite acima do máximo
- **WHEN** o usuário configura prazo de 10 dias
- **THEN** salvar é recusado com 400 informando o máximo de 7 dias

### Requirement: Falhas de consulta
O sistema SHALL tolerar até 5 falhas **consecutivas** de consulta (erro de rede, timeout, 5xx e 429), tentando de novo na consulta seguinte, e SHALL falhar a etapa de forma definitiva, sem nova tentativa da etapa, ao estourar o limite; resposta 4xx (exceto 429) ou erro de configuração SHALL falhar a etapa na hora. Uma consulta bem-sucedida SHALL zerar a contagem (RN-H22).

#### Scenario: Falha intermitente
- **WHEN** duas consultas seguidas recebem 503 e a terceira recebe 200
- **THEN** a etapa continua e a contagem de falhas volta a zero

#### Scenario: Limite estourado
- **WHEN** cinco consultas seguidas falham por timeout
- **THEN** a etapa falha como definitiva citando as cinco falhas, e a requisição inicial não é reenviada

#### Scenario: 404 na consulta
- **WHEN** a consulta recebe 404 e o critério de sucesso da etapa não o aceita
- **THEN** a etapa falha na hora como erro de configuração

### Requirement: Espera agendada, fora da fila
O sistema SHALL manter a execução em Aguardando entre uma consulta e outra, com motivo "consultando" e a próxima consulta prevista, SHALL liberar a vaga de concorrência nesse intervalo e SHALL ocupar uma vaga só durante a consulta. A espera SHALL sobreviver a reinício da instância e retomar as consultas sem repetir a requisição inicial (RN-H23).

#### Scenario: Vaga liberada
- **WHEN** o limite de execuções simultâneas é 1 e uma execução está esperando a próxima consulta
- **THEN** outra execução na fila começa a rodar

#### Scenario: Reinício
- **WHEN** a instância reinicia com uma espera e a próxima consulta já venceu
- **THEN** a consulta é feita ao subir e a requisição inicial não é reenviada

#### Scenario: Reinício durante a consulta
- **WHEN** a instância reinicia no meio de uma consulta
- **THEN** a consulta conta como uma falha consecutiva e a seguinte é agendada, sem reenviar a inicial

### Requirement: Uma consulta por vez
O sistema SHALL garantir que nunca haja duas consultas em andamento para a mesma espera, e SHALL medir o intervalo a partir do fim da anterior, de modo que uma consulta lenta atrasa a seguinte em vez de acumular (RN-H23).

#### Scenario: Consulta lenta
- **WHEN** uma consulta leva 25 s com intervalo de 5 s
- **THEN** a seguinte é prevista para 5 s depois do fim dela, e não há duas em voo

### Requirement: Histórico das consultas
O sistema SHALL registrar cada consulta com número, horário, status HTTP, duração, resultado da avaliação (sem decisão, sucesso, falha, erro) e um resumo mascarado de até 500 caracteres, sem corpo bruto; SHALL manter as 50 últimas consultas por etapa da execução mais a que satisfez a condição, agregando as demais em um contador (RN-H24).

#### Scenario: Muitas consultas
- **WHEN** uma espera chega à consulta 120
- **THEN** o histórico mostra as consultas 71 a 120, e a tela informa "70 consultas anteriores"

#### Scenario: Segredo no resumo
- **WHEN** o servidor devolve o valor de um segredo no corpo
- **THEN** o resumo guardado mostra `••••`

### Requirement: Consultar agora
O sistema SHALL oferecer a ação "Consultar agora" em uma espera, que antecipa a próxima consulta, SHALL registrá-la como manual com o usuário, SHALL contá-la no total de consultas e SHALL recusá-la com 409 quando houver consulta em andamento ou quando a última tiver terminado há menos que o intervalo mínimo (RN-H25).

#### Scenario: Antecipar
- **WHEN** a próxima consulta está a 20 s e o usuário aciona "Consultar agora"
- **THEN** a consulta acontece em até 5 s e fica registrada como manual

#### Scenario: Consulta em andamento
- **WHEN** o usuário aciona a ação enquanto uma consulta está em voo
- **THEN** a resposta é 409 e nenhuma consulta nova começa

#### Scenario: Concorrência com a agendada
- **WHEN** a ação e a consulta agendada disparam no mesmo instante
- **THEN** só uma consulta acontece

### Requirement: Cancelamento, pausa e reexecução
O sistema SHALL parar as consultas quando a execução for cancelada, SHALL manter a espera quando a automação for pausada, e SHALL tratar a reexecução a partir da etapa de polling (RN-E08, RN-E14) como uma nova etapa: reenvia a requisição inicial e reinicia as consultas, deixando isso claro na confirmação (RN-H26).

#### Scenario: Cancelar
- **WHEN** o usuário cancela uma execução esperando
- **THEN** nenhuma consulta nova é enviada e a execução termina como Cancelada

#### Scenario: Reexecutar a etapa
- **WHEN** o usuário reexecuta a partir da etapa de polling
- **THEN** a confirmação avisa que a requisição inicial será enviada de novo e a nova execução começa as consultas do zero

### Requirement: Repetição por item
O sistema SHALL, em uma etapa de polling dentro de "repetir para cada item", fazer o polling de cada item **em sequência**, com espera, contagem e histórico próprios, e SHALL mostrar o prazo total máximo como número de itens vezes o prazo da etapa (RN-H27, RN-S18).

#### Scenario: Três itens
- **WHEN** a repetição tem 3 itens e a etapa termina em 2, 5 e 1 consultas
- **THEN** o segundo item só começa depois do primeiro concluir e cada item guarda as próprias consultas

#### Scenario: Falha de um item
- **WHEN** o polling do segundo item falha por condição de falha
- **THEN** os demais continuam e a execução termina como Concluída com falhas (RN-S20)

#### Scenario: Aviso de prazo total
- **WHEN** o usuário configura prazo de 1 h para uma repetição de até 5 itens
- **THEN** o editor mostra que a execução pode esperar até 5 h

### Requirement: Retorno da etapa de polling
O sistema SHALL devolver como retorno a resposta da consulta que satisfez a condição de sucesso (`status`, `cabecalhos`, `corpo`, acessíveis por `{etapas.chave.corpo.campo}`), mais `consultas` e `duracao_ms`, ou `sem_resposta = true` quando a ação ao vencer for seguir, validando os campos declarados contra o schema tipado (RN-H28, RN-S12, RN-S13).

#### Scenario: Campo do corpo na etapa seguinte
- **WHEN** a etapa `relatorio` conclui com `{"url": "https://x/r.pdf"}`
- **THEN** a etapa seguinte usa `{etapas.relatorio.corpo.url}`

#### Scenario: Campo declarado ausente
- **WHEN** o schema declara `url` obrigatório e a resposta de sucesso não o traz
- **THEN** a etapa falha com "retorno inválido" informando `corpo.url`

### Requirement: Definição na exportação
O sistema SHALL levar na exportação a definição inteira da etapa (requisição inicial, consulta, condições, intervalo, prazo, limites e ação ao vencer), por referência `{segredos.NOME}` e sem valores de segredo, e SHALL não levar o histórico das consultas.

#### Scenario: Round-trip
- **WHEN** o usuário exporta e importa uma automação com polling
- **THEN** a etapa volta com as mesmas condições e limites, sem histórico de consultas
