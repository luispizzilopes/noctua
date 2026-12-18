---
tags: [noctua, regras]
prefixo: RN-D
---
# E-mail

As automações podem enviar um e-mail quando uma execução termina. É um envio **da automação** (ela escolhe conta, destinatários e conteúdo), separado das notificações da central, que seguem só na interface local — ver [[Notificações]] e [[Fora de escopo]].

## Contas de e-mail
- **RN-D01.** Uma conta de e-mail é um servidor SMTP: nome, servidor, porta, segurança (STARTTLS, SSL/TLS ou nenhuma), usuário, senha e o remetente (endereço e nome). Sem usuário, o envio não faz login.
- **RN-D02.** A senha segue a regra dos segredos (RN-P10): cifrada, fora do banco em texto puro, nunca devolvida pela API (a resposta só diz se há senha e se ela está legível), e mascarada em qualquer texto de e-mail, log ou resultado. Na edição, senha ausente mantém a atual e senha vazia a remove.
- **RN-D03.** A conta tem um envio de teste, que manda uma mensagem curta para o endereço informado. Falha do servidor (login recusado, porta errada, tempo esgotado) volta como erro `502` com o motivo em português, nunca com a senha.
- **RN-D04.** Uma conta usada por alguma automação não pode ser excluída.

## Modelos
- **RN-D05.** Um modelo tem nome, assunto e corpo em **texto simples ou HTML**. O assunto é uma linha só.
- **RN-D06.** Assunto e corpo aceitam marcadores: `{automacao}`, `{execucao.estado|motivo|resumo|data|hora|duracao|id}`, `{etapas.chave}`, `{etapas.chave.campo}` e `{variaveis.nome}`. Marcador desconhecido fica como está (o e-mail sai depois da execução e não pode falhar por causa do texto) e `{segredos.NOME}` nunca é resolvido.
- **RN-D07.** Em HTML, os valores trocados nos marcadores entram escapados; quem escreve o HTML é o usuário, não a execução.
- **RN-D08.** O modelo tem prévia com dados de exemplo, sem salvar nada. Um modelo usado por alguma automação não pode ser excluído; alterá-lo vale para as próximas execuções.

## Envio pela automação
- **RN-D09.** Cada automação tem no máximo um envio de e-mail: conta, de 1 a 20 destinatários, quando enviar (sempre, só em sucesso, só em falha) e o conteúdo. Não faz parte da definição versionada (RN-A08); é salvo à parte, como as preferências de notificação, mas viaja na exportação e na importação (RN-D20).
- **RN-D10.** O conteúdo é **um modelo ou uma mensagem simples** escrita na automação, nunca os dois. A mensagem simples é texto, com os mesmos marcadores. O assunto é opcional: com modelo, sobrescreve o dele; sem modelo, o padrão é `{automacao} — {execucao.estado}`.
- **RN-D11.** O e-mail sai quando a execução chega a um estado final. "Sucesso" são Concluída e Concluída sem ação; "falha" são Falhou, Concluída com falhas e Expirada; Rejeitada só conta em "sempre". Puladas e canceladas nunca enviam. Execução de teste sai com o prefixo `[teste]`.
- **RN-D12.** O envio roda depois do commit da execução e nunca a derruba: a falha só é registrada na configuração (último envio e último erro), que a tela mostra.
- **RN-D13.** Todo o texto do e-mail passa pelo mascaramento de segredos (RN-P10) antes de sair.

## Etapa de e-mail no fluxo
- **RN-D14.** Além do envio ao fim da execução, o fluxo tem o tipo de ação **E-mail**: uma etapa que envia a mensagem no meio do caminho, com o que as etapas anteriores produziram. Não chama o Claude, não usa perfil de modelo, espaço de trabalho nem permissões, e uma automação só com etapas de e-mail ativa mesmo sem o Claude Code pronto.
- **RN-D15.** A etapa guarda conta, destinatários (até 20), assunto opcional e, **ou** um modelo cadastrado, **ou** a mensagem simples (a instrução da etapa), nunca os dois. Faz parte da definição versionada (RN-A08) e viaja na exportação por nome de conta e de modelo; a senha nunca viaja (RN-D02), então a importação deixa a conta em branco, com aviso, e a ativação fica bloqueada até escolhê-la.
- **RN-D16.** Salva mesmo incompleta (sem conta ou sem destinatário bloqueia só a ativação, RN-A05), mas recusa o que nunca funcionaria: endereço inválido, modelo e mensagem juntos e referência a segredo na mensagem (`{segredos.…}`: segredo não vai por e-mail).
- **RN-D17.** A mensagem simples usa os marcadores de qualquer instrução (`{variavel}`, `{item}`, `{etapas.chave.campo}`, `{execucao.data|hora}`) e dá erro de configuração se algum não existir. Um modelo usa os marcadores de e-mail (RN-D06), com `{execucao.estado}` = "Em andamento" e o resumo do que já rodou. O assunto padrão é "nome da automação — nome da etapa".
- **RN-D18.** Falha do servidor SMTP falha a etapa como temporária (nova tentativa, RN-E06); conta ou modelo que não existem mais, ou texto inválido, são erro de configuração e não repetem. A etapa devolve os campos `assunto` e `destinatarios` para as seguintes. Etapa opcional (RN-S10) que falha deixa a execução seguir. Execução de teste sai com o prefixo `[teste]`.
- **RN-D19.** O assistente de criação (RN-I01) cria os dois envios: a etapa de e-mail e o e-mail ao terminar. Ele recebe só os **nomes** das contas e dos modelos cadastrados (nunca servidor, usuário nem senha) e precisa usar um nome exato; o `ProposalGuard` recusa conta ou modelo que não existe e devolve a lista real, e, sem nenhuma conta, o assistente deve perguntar e pedir que a pessoa cadastre uma no menu E-mail. Ele nunca pede dados de SMTP no chat.
- **RN-D20.** Exportar e importar levam também o e-mail ao terminar (`definition.email`), por nome de conta e de modelo, sem senha. Se a conta ou o modelo não existe na instância que importa, a automação entra sem esse e-mail e a importação avisa; ao substituir uma automação, o e-mail que ela já tinha é atualizado. É gravado no mesmo commit da importação.
- **RN-D21.** Em e-mail HTML (etapa ou modelo), todo valor que entra por marcador é escapado, para o texto de uma etapa não virar HTML. A exceção é um campo de retorno do tipo **HTML** (`{etapas.chave.campo}` apontando para ele): entra sem escape, só com uma limpeza básica (sem `script`, frames, formulários, atributos `on*` nem links `javascript:`). Um campo de texto com HTML continua aparecendo como código. Campo HTML não serve em condição.
