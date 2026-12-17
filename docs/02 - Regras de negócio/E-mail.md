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
- **RN-D09.** Cada automação tem no máximo um envio de e-mail: conta, de 1 a 20 destinatários, quando enviar (sempre, só em sucesso, só em falha) e o conteúdo. Não faz parte da definição versionada (RN-A08); é salvo à parte, como as preferências de notificação.
- **RN-D10.** O conteúdo é **um modelo ou uma mensagem simples** escrita na automação, nunca os dois. A mensagem simples é texto, com os mesmos marcadores. O assunto é opcional: com modelo, sobrescreve o dele; sem modelo, o padrão é `{automacao} — {execucao.estado}`.
- **RN-D11.** O e-mail sai quando a execução chega a um estado final. "Sucesso" são Concluída e Concluída sem ação; "falha" são Falhou, Concluída com falhas e Expirada; Rejeitada só conta em "sempre". Puladas e canceladas nunca enviam. Execução de teste sai com o prefixo `[teste]`.
- **RN-D12.** O envio roda depois do commit da execução e nunca a derruba: a falha só é registrada na configuração (último envio e último erro), que a tela mostra.
- **RN-D13.** Todo o texto do e-mail passa pelo mascaramento de segredos (RN-P10) antes de sair.
