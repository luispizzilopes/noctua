## Purpose

Define a etapa HTTP síncrona: uma etapa sem Claude que envia uma requisição HTTP configurável, espera a resposta e a entrega como retorno às etapas seguintes. É também a base de requisição, segredos, destino permitido e retorno que as etapas de polling e de callback reutilizam.

## ADDED Requirements

### Requirement: Tipo de ação HTTP sem Claude
O sistema SHALL oferecer o tipo de ação **HTTP**, que não chama o Claude nem usa perfil de modelo, espaço de trabalho ou permissões, e SHALL permitir ativar uma automação cujas etapas sejam só HTTP mesmo sem o Claude Code pronto (RN-H01).

#### Scenario: Ativar sem Claude Code
- **WHEN** a instância não tem o Claude Code pronto e o usuário ativa uma automação só com etapas HTTP válidas
- **THEN** a ativação é aceita

#### Scenario: Etapa mista
- **WHEN** a automação tem uma etapa HTTP e uma etapa de Pesquisa na web e o Claude Code não está pronto
- **THEN** a ativação é recusada citando a etapa que depende do Claude Code

### Requirement: Composição da requisição
O sistema SHALL permitir configurar método (GET, POST, PUT, PATCH, DELETE), URL absoluta `http` ou `https`, headers (lista chave/valor), query params e body, e SHALL aceitar no body os formatos JSON, texto e `application/x-www-form-urlencoded` (RN-H02).

#### Scenario: POST com JSON
- **WHEN** o usuário configura POST, um header `Content-Type: application/json` e um body JSON
- **THEN** a etapa envia exatamente esse método, header e body

#### Scenario: Esquema não permitido
- **WHEN** o usuário informa a URL `file:///etc/passwd` ou `ftp://servidor/arquivo`
- **THEN** salvar é recusado com 400 informando que só `http` e `https` são aceitos

#### Scenario: Corpo em método sem corpo
- **WHEN** o usuário configura GET com body
- **THEN** salvar é recusado com 400 informando que o método não aceita body

### Requirement: Marcadores na requisição
O sistema SHALL resolver na URL, nos headers, nos query params e no body os marcadores de qualquer instrução (`{variavel}`, `{item}`, `{etapas.chave.campo}`, `{execucao.data|hora}`) no momento do envio, e SHALL tratar marcador inexistente como erro de configuração, sem nova tentativa (RN-H03, RN-S02).

#### Scenario: Resultado de etapa anterior na URL
- **WHEN** a URL é `https://api.exemplo.com/jobs/{etapas.criar.id}` e a etapa `criar` devolveu `id = "42"`
- **THEN** a requisição é enviada para `https://api.exemplo.com/jobs/42`

#### Scenario: Marcador inexistente
- **WHEN** o body referencia `{etapas.nao_existe.campo}`
- **THEN** a etapa falha com erro de configuração citando o marcador, sem nova tentativa

### Requirement: Segredos na requisição
O sistema SHALL permitir `{segredos.NOME}` em headers, query params e body, SHALL resolvê-lo só no momento do envio e SHALL tratar segredo inexistente como erro de configuração. O valor do segredo nunca SHALL aparecer em log, resultado, tarefa, resposta da API nem prévia (RN-H04, RN-P10).

#### Scenario: Token no header
- **WHEN** o header `Authorization` é `Bearer {segredos.API_TOKEN}`
- **THEN** a requisição sai com o valor real do segredo e o log da etapa mostra `Bearer ••••`

#### Scenario: Segredo na URL
- **WHEN** a URL contém `{segredos.API_TOKEN}` em um query param
- **THEN** a requisição é enviada com o valor e a URL gravada no log e no histórico mostra `••••`

#### Scenario: Segredo inexistente
- **WHEN** o body referencia `{segredos.NAO_EXISTE}`
- **THEN** a etapa falha com erro de configuração citando o nome, sem enviar nada

#### Scenario: Servidor ecoa o segredo
- **WHEN** o corpo da resposta contém o valor de um segredo
- **THEN** o retorno e o histórico gravados mostram `••••` no lugar do valor

### Requirement: Limites da requisição
O sistema SHALL aplicar timeout padrão de 30 s (máximo 5 min por etapa), no máximo 5 redirects e leitura da resposta até 5 MB, e SHALL falhar a etapa quando algum limite for excedido (RN-H05). O timeout da etapa SHALL respeitar também o tempo máximo da etapa (RN-E05).

#### Scenario: Timeout
- **WHEN** o servidor não responde dentro do timeout configurado
- **THEN** a etapa falha como temporária, sujeita à nova tentativa

#### Scenario: Resposta grande demais
- **WHEN** a resposta passa de 5 MB
- **THEN** a leitura é interrompida e a etapa falha com "resposta grande demais", sem nova tentativa

#### Scenario: Redirects demais
- **WHEN** o servidor encadeia mais de 5 redirects
- **THEN** a etapa falha com erro de configuração informando o limite

### Requirement: Certificado TLS
O sistema SHALL validar o certificado TLS do servidor por padrão, e SHALL permitir desligar a validação apenas por etapa, de forma explícita, com aviso na tela e no resumo de efeitos (RN-H05).

#### Scenario: Certificado inválido
- **WHEN** o servidor apresenta um certificado autoassinado e a validação está ligada
- **THEN** a etapa falha com erro de configuração informando o problema do certificado

#### Scenario: Validação desligada
- **WHEN** o usuário desliga a validação em uma etapa
- **THEN** a etapa aceita o certificado e o resumo de efeitos mostra o aviso

### Requirement: Critério de sucesso
O sistema SHALL tratar como sucesso os status 2xx por padrão e SHALL permitir ao usuário listar os status aceitos; resposta com status fora do critério falha a etapa (RN-H06).

#### Scenario: Status aceito além do 2xx
- **WHEN** o usuário aceita `404` e o servidor responde 404
- **THEN** a etapa conclui com `status = 404`

#### Scenario: Status recusado
- **WHEN** o servidor responde 403 e o critério é o padrão
- **THEN** a etapa falha como definitiva, sem nova tentativa

### Requirement: Nova tentativa na requisição
O sistema SHALL repetir a requisição em falha temporária (timeout, erro de rede, 5xx e 429), com espera crescente e respeitando `Retry-After`, até o máximo configurado (RN-E06); SHALL não repetir outros 4xx nem erro de configuração; e SHALL não repetir POST nem PATCH por padrão (RN-H07).

#### Scenario: 503 temporário em GET
- **WHEN** um GET recebe 503 e depois 200
- **THEN** a etapa conclui na segunda tentativa

#### Scenario: Retry-After
- **WHEN** o servidor responde 429 com `Retry-After: 20`
- **THEN** a próxima tentativa acontece depois de pelo menos 20 s

#### Scenario: POST sem repetição
- **WHEN** um POST recebe 503 e a repetição não foi ligada na etapa
- **THEN** a etapa falha sem nova tentativa

#### Scenario: POST com repetição e chave de idempotência
- **WHEN** o usuário liga a repetição em um POST com chave de idempotência e o servidor responde 503 antes de 200
- **THEN** as duas tentativas enviam o mesmo valor em `Idempotency-Key`

### Requirement: Retorno da etapa HTTP
O sistema SHALL devolver o retorno padronizado da etapa com `status`, `cabecalhos`, `corpo` e `duracao_ms`, SHALL expor os campos de um corpo JSON por `{etapas.chave.corpo.campo}` e SHALL validar os campos de retorno declarados contra o schema tipado da etapa, com o caminho do erro (RN-H08, RN-S12, RN-S13).

#### Scenario: Corpo JSON
- **WHEN** o servidor responde `{"id": "42", "estado": "ok"}` e a etapa se chama `criar`
- **THEN** a etapa seguinte pode usar `{etapas.criar.corpo.id}`

#### Scenario: Campo declarado ausente
- **WHEN** a etapa declara o campo obrigatório `id` e a resposta não o traz
- **THEN** a etapa falha com "retorno inválido" informando o caminho `corpo.id`

#### Scenario: Corpo que não é JSON
- **WHEN** a resposta é texto simples
- **THEN** `corpo` é o texto e a etapa que declara campos extraídos falha com "retorno inválido"

### Requirement: Corpo bruto não guardado por padrão
O sistema SHALL gravar no histórico, por padrão, apenas os campos declarados e um resumo mascarado de até 500 caracteres da resposta, e SHALL permitir ligar o armazenamento do corpo por etapa, sujeito ao limite e à retenção de dados (RN-H09).

#### Scenario: Padrão
- **WHEN** uma etapa HTTP conclui sem armazenamento do corpo
- **THEN** o histórico guarda os campos declarados e o resumo, e não o corpo inteiro

#### Scenario: Armazenamento ligado
- **WHEN** o usuário liga o armazenamento do corpo e a resposta tem 200 KB
- **THEN** o corpo mascarado é guardado e sai junto com a retenção da execução

### Requirement: Destino permitido
O sistema SHALL recusar o envio para destinos de rede interna, a menos que o host esteja na allowlist da instância: loopback, redes privadas, link-local e endereços de metadados de nuvem (como `169.254.169.254`). A checagem SHALL valer para o endereço resolvido no momento do envio e para cada redirect (RN-H10).

#### Scenario: Loopback bloqueado
- **WHEN** a URL é `http://127.0.0.1:15000/api/v1/instance/token/rotate`
- **THEN** a etapa falha com erro de configuração informando que o destino não é permitido, sem enviar a requisição

#### Scenario: Metadados de nuvem
- **WHEN** a URL é `http://169.254.169.254/latest/meta-data/`
- **THEN** a etapa falha com erro de configuração, sem enviar a requisição

#### Scenario: DNS que resolve para IP privado
- **WHEN** o nome `api.exemplo.com` resolve para `10.0.0.5` e o host não está na allowlist
- **THEN** a etapa falha com erro de configuração, sem enviar a requisição

#### Scenario: Redirect para rede interna
- **WHEN** um servidor público responde 302 com `Location: http://192.168.0.10/`
- **THEN** a etapa falha com erro de configuração e a requisição ao destino interno não é enviada

#### Scenario: Host na allowlist
- **WHEN** `localhost:3000` está na allowlist da instância e a URL é `http://localhost:3000/health`
- **THEN** a requisição é enviada

### Requirement: Allowlist de hosts da instância
O sistema SHALL guardar a allowlist de hosts nas configurações da instância, editável só por quem tem o token local, e SHALL tratar um host fora dela como bloqueado mesmo que a automação importada o referencie (RN-H11).

#### Scenario: Automação importada com host interno
- **WHEN** o usuário importa uma automação que chama `http://localhost:9000` e o host não está na allowlist
- **THEN** a importação é aceita como rascunho, avisa que o destino está bloqueado e a execução falha com erro de configuração até o usuário liberar o host

#### Scenario: Entrada inválida na allowlist
- **WHEN** o usuário cadastra `http://x/y` com esquema e caminho
- **THEN** a resposta é 400 informando que só host (e porta opcional) é aceito

### Requirement: Headers sensíveis mascarados
O sistema SHALL mascarar nos logs e no histórico os valores dos headers `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie` e `X-Api-Key`, e de qualquer header cujo nome contenha `token`, `secret` ou `key`, mesmo quando o valor não vier de um segredo (RN-H12).

#### Scenario: Header com valor fixo
- **WHEN** o usuário escreve `X-Api-Key: abc123` diretamente no header
- **THEN** o log mostra `X-Api-Key: ••••`

#### Scenario: Cookie na resposta
- **WHEN** a resposta traz `Set-Cookie: sessao=xyz`
- **THEN** o retorno e o histórico mostram `Set-Cookie: ••••`

### Requirement: Validação ao salvar e ao ativar
O sistema SHALL salvar uma etapa HTTP incompleta (sem URL, por exemplo) e bloquear só a ativação (RN-A05), e SHALL recusar ao salvar o que nunca funcionaria: método ou esquema inválido, header com nome inválido, body em GET, status aceito fora de 100–599 e referência a marcador ou campo que não existe nas etapas anteriores.

#### Scenario: Sem URL
- **WHEN** o usuário salva uma etapa HTTP sem URL
- **THEN** o rascunho é salvo e a ativação é recusada indicando a etapa

#### Scenario: Referência a campo inexistente
- **WHEN** o body usa `{etapas.criar.corpo.id}` e a etapa `criar` não declara nem produz esse campo
- **THEN** salvar é recusado informando a etapa, a referência e os campos disponíveis

### Requirement: Prévia da requisição
O sistema SHALL oferecer a prévia "Testar requisição", que envia a requisição configurada com dados de exemplo informados pelo usuário, sem salvar a etapa, e mostra o request e a response com segredos e headers sensíveis mascarados. A prévia SHALL obedecer à política de destino e aos limites da requisição, e SHALL exigir confirmação para métodos diferentes de GET (RN-H14).

#### Scenario: Prévia de um GET
- **WHEN** o usuário testa um GET para um host permitido
- **THEN** a tela mostra o request, o status, os headers e o corpo da resposta mascarados, sem criar execução

#### Scenario: Prévia de um POST
- **WHEN** o usuário testa um POST
- **THEN** a tela pede confirmação explícita informando método e host antes de enviar

#### Scenario: Destino bloqueado na prévia
- **WHEN** a URL aponta para `http://10.0.0.5`
- **THEN** a prévia falha com a mesma mensagem de destino não permitido, sem enviar a requisição

### Requirement: Efeito externo da etapa HTTP
O sistema SHALL tratar a etapa HTTP como etapa com efeito externo em todas as regras que dependem disso, inclusive "seguir automaticamente" (RN-H13, RN-S27).

#### Scenario: Seguir automaticamente para etapa HTTP
- **WHEN** uma ligação com aprovação tem "seguir automaticamente" e o destino é uma etapa HTTP
- **THEN** salvar e ativar são recusados citando a etapa HTTP como tendo efeito externo
