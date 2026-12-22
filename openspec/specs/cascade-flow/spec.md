# cascade-flow Specification

## Purpose
Define como uma execução decide o próximo passo depois de cada etapa — condições, ramificações, repetição por item, esperas e aprovações manuais — e como chega ao seu estado final.

## Requirements

### Requirement: Saída disponível para as etapas seguintes
O sistema SHALL disponibilizar o retorno de cada etapa concluída para todas as etapas seguintes da mesma execução, inclusive depois de ramificações e junções (RN-S04).

#### Scenario: Junção de ramos
- **WHEN** a execução passou por "Pesquisa" e pelo ramo "Plano" até "Resumo"
- **THEN** a instrução de "Resumo" pode usar os retornos de "Pesquisa" e "Plano"

### Requirement: Avaliação das saídas em ordem
O sistema SHALL avaliar as saídas de uma etapa na ordem definida e seguir a primeira cuja condição seja verdadeira; uma saída sem condição é sempre verdadeira; sem condição verdadeira, segue "caso contrário" se existir (RN-S14, RN-S15).

#### Scenario: Relevância 5
- **WHEN** a Pesquisa retorna `relevancia = 5` e as saídas são "≥ 7 → Plano", "4–6 → Registrar ideia", "caso contrário → encerrar"
- **THEN** a execução segue para "Registrar ideia"

### Requirement: Condições por status, campo e linguagem natural
O sistema SHALL avaliar condições por status da etapa anterior (sucesso, falha, nada encontrado), por campo do retorno com operadores (=, ≠, >, ≥, <, ≤, contém, vazio, não vazio) e por pergunta em linguagem natural respondida pelo Claude com "sim" ou "não" sobre o retorno, sem ferramentas e com o perfil padrão da instância (RN-S05).

#### Scenario: Pergunta em linguagem natural
- **WHEN** a condição é "a pesquisa encontrou alguma feature que o Kerdos ainda não tem?"
- **THEN** o Claude recebe a pergunta e o retorno da etapa, e a resposta "sim" torna a condição verdadeira

#### Scenario: Resposta ambígua
- **WHEN** o Claude não responde claramente "sim" ou "não" após 2 tentativas
- **THEN** a condição é considerada falsa e o motivo fica registrado

### Requirement: Concluída sem ação
O sistema SHALL encerrar a execução como "Concluída sem ação", com o motivo registrado, quando nenhuma saída for seguida, e isso SHALL não contar como falha (RN-S06).

#### Scenario: Nada relevante
- **WHEN** a Pesquisa retorna `relevancia = 2` e não há "caso contrário"
- **THEN** a execução termina "Concluída sem ação" com motivo "nenhuma condição verdadeira após Pesquisa"

### Requirement: Atraso e horário de início
O sistema SHALL, quando a ligação seguida tiver atraso, deixar a execução Aguardando até agora + atraso; com horário de início, até a próxima ocorrência desse horário no fuso da automação; se o horário já passou no dia em que a etapa terminou, a próxima etapa começa imediatamente (RN-S07).

#### Scenario: Começar às 02:00
- **WHEN** a Pesquisa termina à 01:20 e a ligação diz "começar às 02:00"
- **THEN** a execução fica Aguardando até 02:00

#### Scenario: Horário já passou
- **WHEN** a Pesquisa termina às 02:10 e a ligação diz "começar às 02:00"
- **THEN** a próxima etapa entra na fila imediatamente

### Requirement: Aprovação manual
O sistema SHALL, quando a ligação seguida exigir aprovação, colocar a execução em "Aguardando aprovação", emitir evento de aprovação pendente (que gera tarefa e notificação) e só seguir quando o usuário aprovar; ao aprovar, o usuário pode editar a saída da etapa anterior, e a versão editada passa a valer para as etapas seguintes (RN-S08).

#### Scenario: Aprovar com edição
- **WHEN** o usuário aprova o Plano alterando o texto do plano
- **THEN** a execução volta à fila e a etapa seguinte recebe o plano editado, ficando as duas versões no histórico

### Requirement: Expiração de aprovação
O sistema SHALL encerrar como "Expirada" a execução cuja aprovação não for respondida no prazo da automação (padrão 24 h) e SHALL emitir aviso 1 h antes de expirar (RN-S09).

#### Scenario: Prazo vencido
- **WHEN** uma aprovação pedida às 02:00 com prazo de 24 h não é respondida até 02:00 do dia seguinte
- **THEN** a execução termina "Expirada" em até 1 minuto após o prazo

#### Scenario: Aviso prévio
- **WHEN** falta 1 h para a aprovação expirar
- **THEN** é emitido o evento "aprovação expirando em 1 h" uma única vez

### Requirement: Rejeição — encerrar
O sistema SHALL permitir rejeitar escolhendo "encerrar", com motivo opcional; a execução termina "Rejeitada" e não conta como falha para suspensão (RN-S22, RN-S23).

#### Scenario: Encerrar
- **WHEN** o usuário rejeita o Plano escolhendo encerrar com motivo "fora do escopo"
- **THEN** a execução termina Rejeitada com esse motivo

### Requirement: Rejeição — refazer
O sistema SHALL permitir rejeitar escolhendo "pedir para refazer" com comentário obrigatório; a etapa anterior roda de novo recebendo a saída original e o comentário, e a aprovação é pedida outra vez; o limite de refações por execução (padrão 3) SHALL ser respeitado, e todas as versões da saída ficam no histórico (RN-S24, RN-S25).

#### Scenario: Refazer sem comentário
- **WHEN** o usuário pede para refazer sem comentário
- **THEN** a resposta é 400

#### Scenario: Limite de refações
- **WHEN** a etapa já foi refeita 3 vezes e o usuário pede para refazer de novo
- **THEN** a resposta é 409 e o usuário só pode aprovar ou encerrar

### Requirement: Etapa opcional
O sistema SHALL, quando uma etapa opcional falhar depois das tentativas, continuar a execução pelas saídas da etapa como se tivesse status "falha", e o estado final SHALL ser no máximo "Concluída com falhas" (RN-S10).

#### Scenario: Opcional falha
- **WHEN** a etapa opcional "Registrar ideia" falha e as demais concluem
- **THEN** a execução termina "Concluída com falhas" com a falha parcial registrada

### Requirement: Repetição por item
O sistema SHALL, numa etapa com repetição, criar uma sub-execução por item da lista de origem, até o máximo configurado (padrão 5), executadas uma de cada vez na ordem da lista, com `{item}` disponível; itens excedentes aparecem no resultado como "não processados" (RN-S17, RN-S18).

#### Scenario: Sete features com máximo 5
- **WHEN** a Pesquisa retorna 7 features e o máximo é 5
- **THEN** as 5 primeiras são processadas em sequência e 2 aparecem como "não processados"

### Requirement: Etapas dentro e depois da repetição
O sistema SHALL executar, para cada item, todas as etapas do bloco de repetição antes de passar ao próximo item; a etapa logo após o bloco recebe a lista dos resultados de todos os itens (RN-S19).

#### Scenario: Um PR por feature
- **WHEN** o bloco contém "Implementar" e "Abrir PR" e depois vem "Resumo"
- **THEN** cada feature passa por Implementar e Abrir PR antes da próxima, e "Resumo" recebe a lista com os resultados das features

### Requirement: Falha parcial em repetição
O sistema SHALL não interromper os demais itens quando um item falhar; a execução termina "Concluída com falhas" se ao menos um item falhar e outro tiver sucesso, e "Falhou" se todos falharem (RN-S20).

#### Scenario: Todos os itens falham
- **WHEN** os 3 itens de uma repetição falham
- **THEN** a execução termina "Falhou"

### Requirement: Estado final da execução
O sistema SHALL definir o estado final como: "Concluída" se todas as etapas seguidas concluíram; "Concluída sem ação" se o caminho terminou por falta de condição verdadeira sem falhas; "Concluída com falhas" se houve falha de etapa opcional ou de parte dos itens; "Falhou" se uma etapa obrigatória falhou após as tentativas ou todos os itens falharam.

#### Scenario: Etapa obrigatória falha
- **WHEN** a etapa obrigatória "Plano" falha após 3 tentativas
- **THEN** a execução termina "Falhou" e as etapas seguintes não rodam
