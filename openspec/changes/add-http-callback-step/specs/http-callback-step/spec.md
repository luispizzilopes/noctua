## Purpose

Define a etapa HTTP com callback: uma etapa sem Claude que envia uma requisição, espera uma chamada de volta (webhook) com um token de uso único e usa o corpo recebido como retorno, só então liberando a execução. Inclui a rota pública do callback e as defesas dela.

## ADDED Requirements

### Requirement: Tipo de ação HTTP com callback
O sistema SHALL oferecer o tipo de ação **HTTP com callback**, que não chama o Claude, reutiliza o modelo de requisição, os segredos e a política de destino da etapa HTTP e SHALL conter o fluxo: gerar o token, enviar a requisição, aguardar o callback, usar o corpo como retorno e só então seguir (RN-H29).

#### Scenario: Fluxo completo
- **WHEN** a requisição inicial é aceita e o serviço chama o endereço de callback com `{"status": "ok"}`
- **THEN** a etapa conclui com esse corpo como retorno e a execução segue para a próxima etapa

#### Scenario: Ativar sem Claude Code
- **WHEN** a instância não tem o Claude Code pronto e a automação só tem etapas HTTP
- **THEN** a ativação é aceita

### Requirement: Token de callback de uso único
O sistema SHALL gerar para cada etapa em execução um token aleatório de alta entropia (pelo menos 32 bytes, codificado em base64url), guardado apenas como hash, válido para **uma** chamada e SHALL derivá-lo de modo que as novas tentativas da requisição inicial da mesma etapa reenviem o mesmo token, enquanto uma etapa refeita receba outro (RN-H30).

#### Scenario: Mesmo token nas tentativas
- **WHEN** a requisição inicial falha por timeout e é repetida
- **THEN** as duas tentativas enviam o mesmo token

#### Scenario: Etapa refeita
- **WHEN** o usuário reexecuta a partir da etapa com callback
- **THEN** a nova execução usa um token diferente e o anterior deixa de valer

#### Scenario: Banco sem token
- **WHEN** o banco é inspecionado
- **THEN** ele contém só o hash do token, nunca o valor

### Requirement: Marcadores do callback
O sistema SHALL disponibilizar `{callback.url}` e `{callback.token}` na URL, nos headers, nos query params e no body da requisição inicial, e SHALL avisar ao salvar quando nenhum marcador for usado, sem recusar (RN-H30).

#### Scenario: URL no body
- **WHEN** o body é `{"callback": "{callback.url}"}`
- **THEN** a requisição enviada traz a URL completa do callback, com a URL pública base quando configurada

#### Scenario: Sem marcador
- **WHEN** a etapa não usa nenhum marcador do callback
- **THEN** salvar é aceito com o aviso "o serviço precisa já ter o callback configurado"

#### Scenario: Marcador fora da etapa
- **WHEN** uma etapa anterior ou seguinte usa `{callback.url}`
- **THEN** salvar é recusado informando que o marcador só existe na própria etapa

### Requirement: Requisição inicial aceita
O sistema SHALL conferir a resposta da requisição inicial pelo critério de "aceita" (padrão 2xx), SHALL guardá-la mascarada só no histórico, sem incluí-la no retorno nem nos marcadores, e SHALL só passar à espera depois de aceita; falha antes de aceita segue a nova tentativa da etapa HTTP e nunca deixa uma espera pendente (RN-H31).

#### Scenario: Inicial recusada
- **WHEN** a requisição inicial recebe 500 e esgota as tentativas
- **THEN** a etapa falha e nenhuma espera nem token válido fica pendente

#### Scenario: Resposta inicial fora do retorno
- **WHEN** a inicial devolve `{"jobId": "9"}` e o callback traz `{"resultado": "ok"}`
- **THEN** o retorno da etapa tem só o corpo do callback

#### Scenario: Servidor de teste
- **WHEN** a inicial é aceita com 202
- **THEN** a execução passa a Aguardando com o motivo "chamada"

### Requirement: Não reenvio após aceita
O sistema SHALL não reenviar a requisição inicial depois de aceita, por vencimento do prazo, reinício da instância ou nova tentativa da etapa, e SHALL tratar a reexecução explícita da etapa como nova requisição com novo token (RN-H31, RN-H39).

#### Scenario: Reinício
- **WHEN** a instância reinicia com uma espera pendente
- **THEN** a espera continua com o mesmo token e a requisição não é reenviada

#### Scenario: Expiração
- **WHEN** o prazo vence
- **THEN** nenhuma requisição é enviada e a ação ao vencer é aplicada

### Requirement: Espera fora da fila
O sistema SHALL manter a execução Aguardando com o motivo "chamada" e o prazo, liberando a vaga de concorrência durante a espera, e SHALL devolvê-la à fila quando o callback válido chegar (RN-H32).

#### Scenario: Vaga liberada
- **WHEN** o limite é 1 execução simultânea e uma execução espera um callback
- **THEN** outra execução na fila começa a rodar

#### Scenario: Callback retoma
- **WHEN** o callback válido chega
- **THEN** a execução vai para a fila e a etapa conclui usando o corpo recebido

### Requirement: Prazo da espera
O sistema SHALL exigir um prazo (padrão 24 h, máximo 30 dias, contado a partir da requisição aceita) e SHALL aplicar ao vencer a ação escolhida: **expirar** (padrão, execução Expirada) ou **seguir** com resultado marcado `sem_resposta` (RN-H32).

#### Scenario: Expirar
- **WHEN** o prazo de 24 h vence sem callback e a ação é expirar
- **THEN** a execução termina como Expirada com o motivo "prazo do callback esgotado" e o token deixa de valer

#### Scenario: Seguir sem resposta
- **WHEN** o prazo vence e a ação é seguir
- **THEN** a etapa conclui com `sem_resposta = true` e o token deixa de valer

#### Scenario: Prazo acima do máximo
- **WHEN** o usuário configura 45 dias
- **THEN** salvar é recusado com 400 informando o máximo de 30 dias

### Requirement: Prorrogação da espera
O sistema SHALL permitir ao usuário prorrogar o prazo de uma espera pendente de 1 minuto a 30 dias por vez, até 3 prorrogações por padrão (de 0 a 10), contando a partir do momento da prorrogação se o prazo já venceu, SHALL reenviar o aviso de 1 h antes para o novo prazo e SHALL recusar prorrogar espera já concluída (RN-H32, RN-S28).

#### Scenario: Prorrogar
- **WHEN** o usuário prorroga em 2 h uma espera que vence em 10 min
- **THEN** o prazo passa a vencer em 2 h e 10 min e o aviso é reagendado

#### Scenario: Limite
- **WHEN** o usuário tenta a quarta prorrogação com o limite padrão
- **THEN** a resposta é 409 informando o limite

### Requirement: Retorno da etapa com callback
O sistema SHALL devolver como retorno o que chegou no callback (`corpo`, acessível por `{etapas.chave.corpo.campo}`, `cabecalhos`, `query` e `recebido_em`), validado contra o schema tipado; corpo fora do schema SHALL falhar a etapa com "retorno inválido" e o caminho do erro, sem manter a espera aberta (RN-H33, RN-S13).

#### Scenario: Campo declarado
- **WHEN** o callback traz `{"url": "https://x/r.pdf"}` e a etapa declara `url`
- **THEN** a etapa seguinte usa `{etapas.relatorio.corpo.url}`

#### Scenario: Corpo inválido
- **WHEN** o schema exige `url` e o callback chega sem ele
- **THEN** a etapa falha com "retorno inválido" informando `corpo.url`

#### Scenario: Corpo que não é JSON
- **WHEN** o callback chega com texto simples
- **THEN** `corpo` é o texto e a etapa que declara campos falha com "retorno inválido"

### Requirement: Condição de falha do callback
O sistema SHALL permitir uma condição de falha opcional sobre o status e os campos do corpo recebido (sem linguagem natural), e SHALL falhar a etapa, em vez de concluir, quando ela for verdadeira (RN-H34).

#### Scenario: Serviço avisa que falhou
- **WHEN** o callback traz `{"status": "failed"}` e a falha é `corpo.status == "failed"`
- **THEN** a etapa falha como definitiva, com o corpo mascarado no detalhe

### Requirement: Validação do remetente
O sistema SHALL permitir exigir do remetente um segredo compartilhado em um header de nome configurável, ou uma assinatura HMAC-SHA256 do corpo bruto em hexadecimal (com prefixo `sha256=` opcional) em um header de nome configurável, ambos com segredo vindo do cofre, e SHALL comparar em tempo constante. Callback que falha a validação SHALL ser rejeitado sem consumir o token (RN-H35).

#### Scenario: Assinatura válida
- **WHEN** o corpo chega com a assinatura HMAC correta
- **THEN** o callback é aceito e o token consumido

#### Scenario: Assinatura inválida
- **WHEN** a assinatura não confere
- **THEN** a resposta é a genérica de rejeição, o token continua válido e a espera segue

#### Scenario: Sem o header
- **WHEN** a validação está ligada e o header não vem
- **THEN** o callback é rejeitado como inválido

### Requirement: Rota pública do callback
O sistema SHALL receber o callback em `POST` ou `PUT` `/api/v1/callbacks/{token}`, fora do token Bearer, validando apenas o token da espera, e SHALL responder `202` sem corpo ao aceitar e, para token inválido, desconhecido, consumido, expirado ou cancelado, uma resposta genérica e idêntica (mesmo status, corpo e cabeçalhos), sem revelar se a espera existe (RN-H36).

#### Scenario: Chamada válida
- **WHEN** o serviço chama a URL com o token da espera
- **THEN** a resposta é 202 sem dados da execução

#### Scenario: Respostas idênticas
- **WHEN** chega uma chamada com token inexistente e outra com token já consumido
- **THEN** as duas recebem a mesma resposta

#### Scenario: Método não aceito
- **WHEN** a rota recebe `GET`
- **THEN** a resposta é a genérica de rejeição

#### Scenario: Demais rotas continuam protegidas
- **WHEN** uma chamada sem Bearer vem para qualquer rota diferente da de callback
- **THEN** a resposta é 401

### Requirement: Limites da rota de callback
O sistema SHALL recusar corpo acima de 1 MB e SHALL limitar cada token a 10 chamadas por minuto e cada origem a 60 por minuto, respondendo 429 genérico ao exceder, sem CORS e sem eco do que foi recebido (RN-H36).

#### Scenario: Corpo grande
- **WHEN** o callback traz 2 MB
- **THEN** a resposta é 413 e o token não é consumido

#### Scenario: Excesso de chamadas
- **WHEN** um token recebe 11 chamadas inválidas em um minuto
- **THEN** a 11ª recebe 429

#### Scenario: Origem cruzada
- **WHEN** um navegador envia uma requisição pré-voo `OPTIONS` para a rota
- **THEN** nenhum cabeçalho de CORS é devolvido

### Requirement: Consumo único e concorrente
O sistema SHALL consumir o token de forma atômica, de modo que duas chamadas simultâneas com o mesmo token retomem a execução **uma única vez** e a segunda receba a resposta genérica de rejeição (RN-H38).

#### Scenario: Chamadas simultâneas
- **WHEN** dois callbacks válidos chegam com o mesmo token no mesmo instante
- **THEN** só um corpo vira o retorno e a etapa é concluída uma vez

#### Scenario: Reutilização
- **WHEN** o serviço chama de novo depois do primeiro callback aceito
- **THEN** a resposta é a genérica e o retorno da etapa não muda

### Requirement: Cancelamento e pausa
O sistema SHALL invalidar o token ao cancelar ou pular a execução e SHALL manter a espera quando a automação for pausada (RN-H39).

#### Scenario: Cancelar
- **WHEN** o usuário cancela a execução esperando
- **THEN** um callback posterior recebe a resposta genérica e nada é gravado

### Requirement: Reexecução da etapa
O sistema SHALL tratar a reexecução a partir da etapa com callback como nova requisição com novo token, avisando isso na confirmação, e SHALL manter uma espera pendente esperando o mesmo callback (RN-H39, RN-E14).

#### Scenario: Confirmação
- **WHEN** o usuário escolhe reexecutar a partir da etapa com callback
- **THEN** a confirmação avisa que a requisição será enviada de novo com novo endereço de callback

### Requirement: Callback manual
O sistema SHALL permitir ao usuário enviar um callback manual a uma espera, com corpo e headers escolhidos, pela API autenticada, registrado no histórico como enviado manualmente pelo usuário, dispensando a validação do remetente e consumindo o token como um callback real (RN-H40).

#### Scenario: Simular
- **WHEN** o usuário envia o callback manual `{"status": "ok"}`
- **THEN** a etapa conclui com esse corpo e o histórico registra "enviado manualmente por [usuário]"

#### Scenario: Sem espera
- **WHEN** a ação é usada em execução que não espera callback
- **THEN** a resposta é 409

### Requirement: Repetição por item
O sistema SHALL, em uma etapa com callback dentro de "repetir para cada item", dar a cada item a própria espera e o próprio token, em sequência, e mostrar o prazo total máximo como itens vezes o prazo (RN-H41, RN-S18).

#### Scenario: Dois itens
- **WHEN** a repetição tem 2 itens
- **THEN** o segundo item só envia a requisição depois de o callback do primeiro chegar

### Requirement: Dados recebidos
O sistema SHALL gravar no histórico, por padrão, os campos declarados e um resumo mascarado de até 500 caracteres do corpo, mascarar headers sensíveis e segredos, e SHALL permitir guardar o corpo inteiro por etapa, sujeito ao limite e à retenção (RN-H42).

#### Scenario: Header sensível
- **WHEN** o callback traz `Authorization: Bearer abc`
- **THEN** o histórico mostra `Authorization: ••••`

### Requirement: Token fora dos logs
O sistema SHALL nunca gravar o token em logs, métricas, traces, mensagens de erro, tela ou resposta da API depois de gerado, e SHALL registrar chamadas ao callback com o caminho mascarado (`/api/v1/callbacks/••••`) (RN-H44).

#### Scenario: Log de acesso
- **WHEN** um callback chega
- **THEN** nenhum log contém o valor do token

### Requirement: Definição na exportação
O sistema SHALL levar na exportação a definição da etapa (requisição, prazo, ação ao vencer, validação do remetente por nome de segredo e condição de falha) e SHALL nunca levar tokens, hashes de token nem a URL pública base.

#### Scenario: Round-trip
- **WHEN** o usuário exporta e importa a automação
- **THEN** a etapa volta com a mesma configuração e nenhuma espera pendente
