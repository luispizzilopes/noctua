---
tags: [noctua, regras, glossario]
---
# Glossário

O negócio gira em torno de dez conceitos; as demais notas usam estes nomes.

| Conceito | O que é | Exemplo |
| --- | --- | --- |
| **Automação** | Conjunto nomeado de etapas, com um ou mais gatilhos e um destino de resultados — [[Automações]] | "Novas features do Kerdos" |
| **Etapa** | Uma instrução executada pelo Claude Code, com modelo, permissões e local de trabalho próprios — [[Etapas e cascata]] | "Pesquisar tendências de apps financeiros" |
| **Gatilho** | Regra que decide quando a automação ou etapa começa — [[Gatilhos e agendamentos]] | Todo dia às 01:00; a cada 30 min; ao terminar a etapa anterior |
| **Cascata** | Ligação entre etapas em que a saída de uma vira entrada da seguinte, com condição opcional | Pesquisa → Plano → Implementação |
| **Execução** | Uma rodada concreta de uma automação, do gatilho até o fim da última etapa — [[Execuções e retorno]] | Execução de 16/12 às 01:00 |
| **Resultado** | O retorno final do Claude em uma etapa: resumo, conteúdo, arquivos alterados, links e status | "Encontrei 2 features; plano em plano.md" |
| **Espaço de trabalho** | Pasta local ou repositório onde uma etapa pode ler e escrever — [[Permissões e segurança]] | ~/projetos/kerdos |
| **Perfil de modelo** | Escolha do modelo de LLM e seus parâmetros, reutilizável entre etapas — [[Modelos de LLM]] | "Rápido", "Profundo" |
| **Destino** | Para onde os resultados viram tarefas: um quadro Kanban ou uma TODO list — [[Kanban e TODO]] | Quadro "Kerdos", coluna "Para revisar" |
| **Tarefa** | Cartão ou item criado no destino a partir de um resultado | "PR #42: exportar relatório em PDF" |
| **Conversa do assistente** | Diálogo gravado com o Claude para criar ou editar uma automação, com alvo e propostas — [[Assistente de automações]] | "Editando: Preço do MacBook" |
| **Proposta aplicada** | Proposta do assistente já confirmada; nunca pode ser aplicada de novo | Cartão "Aplicada em 23/12" |
