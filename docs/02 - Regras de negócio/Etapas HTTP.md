---
tags: [noctua, regras]
prefixo: RN-H
---
# Etapas HTTP

Uma etapa do tipo **HTTP** envia uma requisição configurável a um serviço externo, espera a resposta e a entrega como retorno às etapas seguintes. Não passa pelo Claude: é determinística, não gasta uso da assinatura e fica dentro do contrato de segredos, retorno e nova tentativa de qualquer outra etapa. É a base reaproveitada pela etapa de polling (RN-H16 a RN-H28) e pela de callback (próxima mudança, a partir de RN-H29).

## Tipo e composição
- **RN-H01.** O tipo de ação **HTTP** não chama o Claude nem usa perfil de modelo, espaço de trabalho ou permissões, e não registra modelo nem consumo. Uma automação só com etapas HTTP ativa mesmo sem o Claude Code pronto; com uma etapa que depende dele, a ativação é recusada citando a etapa. Mantém o ciclo comum da etapa: tempo máximo (RN-E05), nova tentativa (RN-E06), cancelamento, log e tempo real.
- **RN-H02.** A requisição tem método (GET, POST, PUT, PATCH ou DELETE), URL absoluta `http` ou `https`, headers (chave/valor), query params e body em JSON, texto ou `application/x-www-form-urlencoded`. Outros esquemas (`file:`, `ftp:`) e body em GET são recusados ao salvar. Faz parte da definição versionada (RN-A08).
- **RN-H03.** URL, headers, query e body aceitam os marcadores de qualquer instrução (RN-S02), resolvidos no momento do envio. Marcador inexistente é erro de configuração, sem nova tentativa.
- **RN-H04.** `{segredos.NOME}` vale em headers, query e body (e na URL), é resolvido só no envio (RN-P10) e nunca aparece em log, resultado, tarefa, resposta da API nem prévia. Segredo inexistente é erro de configuração e nada é enviado. Se o servidor ecoar o valor, o que é gravado mostra `••••`.

## Limites e resposta
- **RN-H05.** Timeout padrão de 30 s (até 5 min por etapa, e sempre dentro do tempo máximo da etapa), até 5 redirects e leitura da resposta até 5 MB. Estourar o timeout é falha temporária; resposta grande demais e redirects demais são definitivas. O certificado TLS é validado por padrão; desligar a validação é opção explícita por etapa, com aviso na tela e no resumo de efeitos.
- **RN-H06.** O critério de sucesso padrão é 2xx; o usuário pode listar os status aceitos (100 a 599). Status fora do critério falha a etapa como definitiva.
- **RN-H07.** Nova tentativa (RN-E06): repetem timeout, erro de rede, 5xx e 429, com espera crescente que respeita `Retry-After` (com teto de 10 min, acima do qual a etapa falha como temporária). Outros 4xx e erros de configuração não repetem. **POST e PATCH não repetem por padrão**; com a opção ligada na etapa, as tentativas enviam o mesmo `Idempotency-Key`, estável entre as tentativas da mesma etapa (e do mesmo item) numa execução e diferente entre execuções, salvo se o usuário já definiu um.
- **RN-H08.** O retorno tem `status`, `cabecalhos`, `corpo` e `duracao_ms`. Corpo JSON é exposto por caminho (`{etapas.chave.corpo.campo}`); outro formato vira texto. Os campos de retorno declarados pelo usuário são validados (RN-S12, RN-S13) com o caminho do erro (ex.: `corpo.id`).
- **RN-H09.** O corpo bruto **não** é guardado por padrão: o histórico leva só os campos declarados e um resumo mascarado de até 500 caracteres. O corpo só entra no retorno guardado quando o usuário liga o armazenamento na etapa (mascarado, truncado em 1 MB, sujeito à retenção de dados) ou quando uma etapa seguinte o usa (`{etapas.chave.corpo…}`), porque a cascata lê o retorno guardado.

## Destino
- **RN-H10.** Destinos de rede interna são recusados, salvo host na allowlist: loopback, redes privadas, link-local (inclusive metadados de nuvem como `169.254.169.254`), CGNAT e `0.0.0.0`, também quando o IPv4 vem mapeado em IPv6. A checagem vale para o endereço **resolvido no momento da conexão** e para cada redirect. Falha como erro de configuração, sem enviar a requisição.
- **RN-H11.** A allowlist é da **instância** (host e porta opcional, sem esquema nem caminho), editável só com o token local. Liberar `localhost:3000` libera só essa combinação. Uma automação importada nunca amplia a lista: o host bloqueado só falha na execução até a pessoa liberá-lo.
- **RN-H12.** Nos logs e no histórico, os valores dos headers `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie` e `X-Api-Key`, e de qualquer header cujo nome contenha `token`, `secret` ou `key`, aparecem como `••••`, mesmo quando digitados à mão.

## Efeito externo, prévia e portabilidade
- **RN-H13.** A etapa HTTP tem efeito externo: não pode ser destino de "seguir automaticamente" (RN-S27, conferido ao salvar e ao ativar) e entra no resumo de efeitos da aprovação (RN-S29) com método, host e aviso quando o TLS está desligado.
- **RN-H14.** A edição tem a prévia **Testar requisição**: envia a requisição com dados de exemplo, sem salvar e sem criar execução, mostrando request e response mascarados. Obedece à política de destino e aos limites, e exige confirmação explícita (método e host) fora de GET.
- **RN-H15.** A exportação leva a definição da etapa com as referências `{segredos.NOME}` por nome, nunca valores (RN-A13). A importação avisa de segredo ausente e de host fora da allowlist; só a ativação fica bloqueada, e a allowlist da instância não muda.

## Polling
Uma etapa **HTTP com polling** envia uma requisição inicial (opcional) e depois uma requisição de **consulta**, repetida até uma condição de sucesso ou de falha ser verdadeira. Não abre nenhuma porta de entrada. Cada consulta é uma passagem da etapa pela fila; entre duas, a execução fica Aguardando ([[ADR-13 Polling como espera agendada pela fila]]).

- **RN-H16.** O tipo **HTTP com polling** não chama o Claude e reutiliza o modelo de requisição, os segredos, a política de destino (RN-H10) e o critério de aceitação (RN-H06) da etapa HTTP. Uma automação só com etapas HTTP e de polling ativa sem o Claude Code pronto. Tem efeito externo: não pode ser destino de "seguir automaticamente" (RN-S27) e o resumo de efeitos (RN-S29) mostra método e host da inicial e da consulta, o intervalo e o prazo.
- **RN-H17.** A requisição inicial é opcional e enviada **uma única vez**, conferida pelo critério de "aceita". A resposta só serve à consulta (`{requisicao.status}`, `{requisicao.cabecalhos.nome}`, `{requisicao.corpo.campo}`) e ao histórico, mascarada e truncada em 64 KB. Não entra no retorno nem nos marcadores das etapas seguintes. Sem inicial, a primeira consulta sai na hora e `{requisicao.*}` é recusado ao salvar.
- **RN-H18.** A consulta repete a mesma requisição, com marcadores, `{requisicao.*}` e `{segredos.NOME}` resolvidos a cada envio, sob os limites, o timeout (30 s por consulta), o mascaramento e a política de destino da etapa HTTP. O destino é conferido a cada consulta; DNS que passa a apontar para IP privado falha como erro de configuração.
- **RN-H19.** Cada resposta é avaliada na ordem **falha → sucesso → continuar**. As condições usam o status e campos do corpo JSON (RN-S05), sem pergunta em linguagem natural (400 ao salvar). A condição de sucesso é obrigatória na ativação (rascunho pode salvar sem). Campo ausente ou corpo não JSON torna a condição **falsa** e a consulta fica "sem decisão". Caminhos são conferidos ao salvar contra o schema declarado.
- **RN-H20.** Intervalo padrão de 30 s (mínimo 5 s, máximo 1 h), medido a partir do **fim** da consulta anterior. Backoff fixo (padrão) ou exponencial (fator 2, teto de 10 min). 429 ou 503 com `Retry-After` empurra a próxima consulta para depois do prazo informado.
- **RN-H21.** Prazo total padrão de 1 h (máximo 7 dias), contado do fim da requisição inicial ou do início da etapa, e máximo de consultas padrão de 200 (máximo 1000). Ao vencer, a **ação** escolhida: **expirar** (padrão, execução Expirada, com o número de consultas) ou **seguir** com `sem_resposta = true`.
- **RN-H22.** Até **5 falhas consecutivas** de consulta (rede, timeout, 5xx, 429) são toleradas; sucesso de transporte zera a contagem; ao estourar, a etapa falha de forma **definitiva**, sem RN-E06 e sem reenviar a inicial. 4xx (exceto 429) e erro de configuração falham na hora. Só a requisição inicial segue RN-E06 (e POST/PATCH só repetem com idempotência, RN-H07). O tempo máximo da etapa (RN-E05) vale por consulta; o prazo vale para o conjunto.
- **RN-H23.** Entre consultas a execução fica **Aguardando** com motivo "consultando" e a próxima consulta prevista; **não ocupa vaga** de concorrência (RN-L*), que é tomada só durante a consulta, pela fila comum. A espera é persistida e sobrevive a reinício; a retomada acontece em até 5 s do horário previsto. Nunca há duas consultas em voo para a mesma espera. Ao subir, a consulta que estava em voo conta como falha consecutiva e a inicial não é reenviada.
- **RN-H24.** Cada consulta é registrada com número, horário, status, duração, resultado (sem decisão, sucesso, falha, erro) e resumo mascarado de até 500 caracteres, sem corpo bruto. Ficam as **50 últimas** mais a que satisfez a condição; as demais viram um contador. O detalhe segue a retenção dos logs (RN-E11); o contador não expira.
- **RN-H25.** **Consultar agora** antecipa a próxima consulta, registrada como manual com o usuário e contada no total. Recusada com 409 se há consulta em voo ou se a última terminou há menos que o intervalo mínimo (5 s).
- **RN-H26.** Cancelar a execução para as consultas; pausar a automação mantém a espera. Reexecutar a partir da etapa (RN-E08, RN-E14) é uma etapa nova: **reenvia a inicial** e recomeça as consultas, e a confirmação avisa isso.
- **RN-H27.** Em "repetir para cada item", o polling é feito item a item, em sequência (RN-S18), com espera, contagem e histórico próprios; a falha de um item segue RN-S20. O editor mostra o prazo total máximo (itens × prazo).
- **RN-H28.** O retorno é a resposta da consulta que satisfez o sucesso (`status`, `cabecalhos`, `corpo`) mais `consultas`, `duracao_ms` e `sem_resposta`, validado contra o schema tipado (RN-S12, RN-S13). A exportação leva a definição inteira, sem valores de segredo e sem o histórico.

## Validação
Ao salvar, uma etapa incompleta (sem URL, por exemplo) vale como rascunho e só a ativação (RN-A05) é bloqueada; é recusado o que nunca funcionaria: método ou esquema inválido, header com nome inválido, body em GET, status fora de 100–599 e referência a campo que não existe nas etapas anteriores.

O assistente de automações cria e edita etapas HTTP citando só nomes de segredos, e a pessoa revisa a requisição antes de criar ([[Assistente de automações]], RN-I13, [[ADR-12 Etapa HTTP sem LLM e política de destino]]).

Relacionado: [[Etapas e cascata]], [[Execuções e retorno]], [[Permissões e segurança]], [[E-mail]], [[ADR-12 Etapa HTTP sem LLM e política de destino]], [[ADR-13 Polling como espera agendada pela fila]].
