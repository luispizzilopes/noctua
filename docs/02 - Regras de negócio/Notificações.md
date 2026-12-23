---
tags: [noctua, regras]
prefixo: RN-N
---
# Notificações

Todas as notificações são geradas e exibidas pelo próprio Noctua, na interface local. Canais externos (e-mail, Slack, celular) para as notificações ficam fora da versão inicial — ver [[Fora de escopo]]. O envio de e-mail que uma automação faz ao terminar é outra coisa — ver [[E-mail]].

## Central de notificações
- **RN-N01.** A interface tem uma central de notificações sempre acessível, com contador de não lidas em todas as telas.
- **RN-N02.** Cada notificação tem: tipo, prioridade, título, mensagem curta, automação de origem, data e hora, e um atalho para o que ela trata.
- **RN-N03.** Podem ser marcadas como lidas individualmente ou todas de uma vez, e filtradas por tipo, prioridade e automação.
- **RN-N04.** Notificações acionáveis permitem agir direto nelas (aprovar, rejeitar, reexecutar, abrir configuração). Depois da ação, ficam como resolvidas.
- **RN-N13.** Qualquer notificação pode ser **excluída** da central, uma a uma ou **todas de uma vez** (com confirmação, sem olhar filtros), inclusive as não lidas e as acionáveis ainda não resolvidas. Excluir só apaga o aviso: a aprovação pendente, a execução e a automação continuam como estão e seguem acessíveis nas próprias telas. As telas conectadas se atualizam na hora (contador e lista).
- **RN-N05.** Ficam na central por 30 dias (configurável). Acionáveis não resolvidas não expiram enquanto a pendência existir.

## Tipos e prioridades
| Evento | Prioridade | Padrão | Acionável |
| --- | --- | --- | --- |
| Aprovação pendente | Alta | Ligada | Aprovar ou rejeitar |
| Execução falhou | Alta | Ligada | Reexecutar, abrir log |
| Automação suspensa por erro | Alta | Ligada | Abrir configuração, reativar |
| Limite de uso da conta atingido | Alta | Ligada | — |
| Ação bloqueada por permissão | Média | Ligada | Liberar permissão |
| Modelo indisponível ou trocado pelo reserva | Média | Ligada | Abrir perfil de modelo |
| Execuções perdidas por máquina desligada | Média | Ligada | Executar agora |
| PR aberto | Média | Ligada | Abrir PR |
| Aprovação expirando em 1 h | Média | Ligada | Aprovar ou rejeitar |
| Callback expirando em 1 h ou vencido sem resposta | Média | Ligada | Prorrogar (RN-H43) |
| Execução concluída | Baixa | Desligada | Abrir resultado |
| Execução concluída sem ação | Baixa | Desligada | Abrir resultado |
| Orçamento da automação atingido | Baixa | Ligada | Abrir configuração |

- **RN-N06.** Por automação, o usuário liga ou desliga cada tipo. Prioridade alta não pode ser desligada, apenas silenciada (RN-N09).

## Agrupamento e silêncio
- **RN-N07.** Eventos iguais da mesma automação em até 1 h são agrupados em uma notificação com contador.
- **RN-N08.** Horário de silêncio (ex.: 23:00–07:00): as notificações entram na central sem alerta e viram um resumo no primeiro acesso depois do período.
- **RN-N09.** Uma automação pode ser silenciada por um período (1 h, 1 dia, até reativar). As notificações continuam registradas, sem alerta.

## Alertas na tela
- **RN-N10.** Com a interface aberta, prioridade alta e média aparecem também como aviso temporário na tela. Baixa só entra na central.
- **RN-N11.** Opcionalmente, o Noctua pode exibir alertas nativos do sistema operacional da própria máquina, para quando a interface estiver fechada. Nada é enviado para fora da máquina.

## Resumo diário
- **RN-N12.** Resumo diário opcional, no horário escolhido, com as últimas 24 h: execuções por estado, PRs abertos, aprovações pendentes e consumo. Aparece na central e, se configurado, como tarefa em um destino.
