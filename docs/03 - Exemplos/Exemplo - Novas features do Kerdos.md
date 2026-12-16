---
tags: [noctua, exemplo, kerdos]
---
# Exemplo — Novas features do Kerdos

Caso que deu origem ao sistema: pesquisar features novas de madrugada, planejar e abrir um PR para revisão de manhã.

- **Gatilho:** horário fixo, todos os dias às 00:00. Execuções perdidas: executar uma vez ao voltar. Sobreposição: pular.
- **Destino:** quadro "Kerdos"; modo "uma por execução"; sucesso → "Para revisar", falha → "Problemas", aprovação → "Decidir".

## Fluxo
```
⏰ 00:00
  └─ 1. Pesquisa (Rápido) → features[], relevancia
       ◇ relevancia ≥ 7 (começar às 01:00)
       │   ↻ para cada feature (máx. 5)
       │     ├─ 2. Plano (Profundo) → planos/<feature>.md
       │     ├─ ✋ aprovação opcional · começar às 02:00
       │     └─ 3. Implementação (Profundo) → branch + PR
       ◇ relevancia 4–6 → 4. Registrar ideia (Rápido)
       ◇ caso contrário → Concluída sem ação
```

1. **Pesquisa** (Pesquisa na web, perfil "Rápido"): buscar features novas em apps de finanças pessoais e comparar com o que o `{app}` já tem. Retorno: `features` (lista) e `relevancia` (0–10).
2. **Ramificação** por relevância — ver RN-S14 em [[Etapas e cascata]].
3. **Plano** (Planejamento, perfil "Profundo", `~/projetos/kerdos`, escrita só em `planos/`), repetido por feature.
4. **Implementação** (Código em repositório, "Profundo", 90 min): escrita no repositório, testes, git e abertura de PR. Retorno: branch, link do PR e status dos testes.
5. **Resultado:** cartão "PR #42 — Exportação de relatório em PDF" em "Para revisar", com resumo da pesquisa, link do plano e do PR. Notificação "PR aberto" agrupada no resumo das 07:00.

Relacionado: [[Kanban e TODO]], [[Permissões e segurança]], [[Protótipo visual]]
