---
tags: [noctua, exemplo]
---
# Exemplo — Atualizar planilha de cotações

Rotina sem código: coletar dados da internet e atualizar uma planilha todo dia de madrugada.

- **Gatilho:** horário fixo, dias úteis às 03:00. Execuções perdidas: ignorar.
- **Destino:** TODO "Rotinas"; modo "só em exceções".

1. **Coleta** (Coleta de dados, perfil "Rápido"): rodar o script `coletar_cotacoes` cadastrado pelo usuário, conferir os valores e atualizar a planilha pela integração de planilhas. Sites permitidos: apenas as fontes de cotação listadas. Token da planilha via cofre de segredos (RN-P10).
2. **Resultado:** em dia normal, nenhuma tarefa — só o registro no histórico. Se uma fonte falhar ou um valor parecer fora do padrão, é criado o item "Cotações de 16/12: 2 valores não atualizados", com detalhes.

Relacionado: [[Kanban e TODO]], [[Gatilhos e agendamentos]]
