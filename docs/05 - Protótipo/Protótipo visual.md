---
tags: [noctua, prototipo]
arquivo: ../prototipo/index.html
---
# Protótipo visual

Esboço navegável da interface, em um único arquivo (HTML, CSS e JS): `noctua/prototipo/index.html`. Abra direto no navegador; todos os dados são fictícios.

Tema escuro por padrão (botão ◐ alterna para claro). O layout se adapta a telas pequenas.

## Telas
| Tela | O que mostra | Regras |
| --- | --- | --- |
| Painel | Resumo das últimas 24 h, execução em andamento, aprovação pendente, próximas execuções | RN-G02, RN-N12 |
| Automações | Lista com estado, gatilho, próxima execução, destino; ativar/pausar; importar; usar modelo | [[Automações]] |
| Editor › Fluxo | Pipeline do Kerdos com ramificação, repetição por item, aprovação; painel da etapa (instrução, modelo, permissões, retorno) | [[Etapas e cascata]] |
| Editor › Gatilhos | Gatilhos, execuções perdidas, sobreposição, prioridade, próximas 5 execuções | [[Gatilhos e agendamentos]] |
| Editor › Destino e notificações | Destino, modo de criação de tarefa, coluna por estado, eventos notificados | [[Kanban e TODO]], [[Notificações]] |
| Editor › Versões | Histórico de versões com diferenças e restauração | RN-A08 a RN-A10 |
| Execuções | Histórico filtrável e detalhe com linha do tempo e log ao vivo | [[Execuções e retorno]] |
| Quadros | Kanban com arrastar e soltar, novos quadros e colunas | [[Kanban e TODO]] |
| TODO lists | Várias listas, itens automáticos e manuais | RN-K02 |
| Notificações | Central com filtros e ações, silêncio, canais, resumo diário | [[Notificações]] |
| Perfis de modelo | Perfis com modelo, esforço, turnos, reserva; consumo por modelo | [[Modelos de LLM]] |
| Configurações | Acesso ao Claude, espaços de trabalho, cofre, limites, instância | [[Permissões e segurança]], [[Limites e concorrência]] |
