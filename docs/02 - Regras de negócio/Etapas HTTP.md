---
tags: [noctua, regras]
prefixo: RN-H
---
# Etapas HTTP

Uma etapa do tipo **HTTP** envia uma requisição configurável a um serviço externo, espera a resposta e a entrega como retorno às etapas seguintes. Não passa pelo Claude: é determinística, não gasta uso da assinatura e fica dentro do contrato de segredos, retorno e nova tentativa de qualquer outra etapa. É a base reaproveitada pelas etapas de polling e de callback (próximas mudanças, a partir de RN-H16).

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

## Validação
Ao salvar, uma etapa incompleta (sem URL, por exemplo) vale como rascunho e só a ativação (RN-A05) é bloqueada; é recusado o que nunca funcionaria: método ou esquema inválido, header com nome inválido, body em GET, status fora de 100–599 e referência a campo que não existe nas etapas anteriores.

O assistente de automações cria e edita etapas HTTP citando só nomes de segredos, e a pessoa revisa a requisição antes de criar ([[Assistente de automações]], RN-I13, [[ADR-12 Etapa HTTP sem LLM e política de destino]]).

Relacionado: [[Etapas e cascata]], [[Execuções e retorno]], [[Permissões e segurança]], [[E-mail]], [[ADR-12 Etapa HTTP sem LLM e política de destino]].
