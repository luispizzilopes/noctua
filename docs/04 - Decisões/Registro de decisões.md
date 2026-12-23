---
tags: [noctua, decisoes]
---
# Registro de decisões

| Data | Tema | Decisão | Regras |
| --- | --- | --- | --- |
| 2026-12-16 | Modelo de distribuição | Open source, cada pessoa roda a própria instância local; sem versão hospedada | [[Viabilidade e uso da assinatura]] |
| 2026-12-16 | Acesso ao Claude | Chamar o `claude` CLI oficial; login feito pelo usuário; alternativa por chave de API | RN-M07 |
| 2026-12-16 | Ramificações na cascata | Permitidas: uma condição pode levar a etapas diferentes, sem laços | RN-S14 a RN-S16 |
| 2026-12-16 | Repetição por item | Incluída na versão inicial, um item de cada vez | RN-S17 a RN-S21 |
| 2026-12-16 | Exportar e importar | Permitido para automações, perfis de modelo e estrutura de quadros, sem segredos | RN-A12 a RN-A16 |
| 2026-12-16 | Formato de exportação | Arquivo `.noctua.json` versionado (`formatVersion: 1`), referências por nome, espaços e segredos como pendências, importação em duas fases com hash | [[ADR-09 Formato de exportação e importação]] |
| 2026-12-16 | Rejeição de aprovação | Usuário escolhe entre encerrar e pedir para refazer com comentário | RN-S22 a RN-S25 |
| 2026-12-16 | Limites padrão | Mantidos: 5 min, 2 simultâneas, 3 tentativas, 5 falhas para suspender | [[Limites e concorrência]] |
| 2026-12-16 | Nome do sistema | **Noctua** | [[Visão geral e princípios]] |
| 2026-12-16 | Notificações | Somente dentro do próprio sistema na versão inicial | [[Notificações]] |
| 2026-12-16 | Protótipo visual | Esboço em HTML único para validar telas | [[Protótipo visual]] |
| 2026-12-16 | Arquitetura | Monorepo; backend .NET com Clean Architecture/DDD/CQRS e frontend React, no padrão do Kerdos | [[MOC Decisões]] (ADR-01 a ADR-08) |
| 2026-12-22 | Reexecução a partir de uma etapa | Retomar de qualquer etapa do caminho percorrido, em qualquer estado final; saídas anteriores reaproveitadas sem consumo; ajustes só para a nova execução; branch de refação com sufixo `-r<N>` | RN-E08, RN-E12 a RN-E14 |
| 2026-12-22 | Política de aprovação | Ação ao expirar por ligação (padrão expirar); seguir sozinho só para destino sem efeito externo; prorrogar prazo com limite; resumo de efeitos na revisão | RN-S26 a RN-S29 |
| 2026-12-22 | Pastas, etiquetas e lote | Pastas de até 3 níveis (excluir sobe o conteúdo, nunca apaga automações); etiquetas cadastradas sem diferenciar caixa, com cor, renomear e mesclar; ações em lote por seleção, pasta ou etiqueta com resultado por automação; formato de exportação passa à versão 2 (pasta e etiquetas por nome) | RN-A04, RN-A17 a RN-A22 |
| 2026-12-22 | Etapa HTTP sem LLM | Tipo de ação que envia requisição sem o Claude; destino decidido na conexão (anti-SSRF) com allowlist da instância; POST/PATCH sem repetição por padrão; corpo bruto não guardado | RN-H01 a RN-H15, [[ADR-12 Etapa HTTP sem LLM e política de destino]] |
| 2026-12-22 | Polling como espera agendada pela fila | Cada consulta é uma passagem pela fila; entre consultas a execução fica Aguardando, sem vaga; `PollDueJob` com tick de 5 s; falha de consulta fora de RN-E06 | RN-H16 a RN-H28, [[ADR-13 Polling como espera agendada pela fila]] |
| 2026-12-22 | Callback de uso único com rota pública mínima | Única rota fora do Bearer, token derivado e guardado como hash, consumo atômico, `Host` público só nessa rota; webhook como gatilho continua fora | RN-H29 a RN-H44, [[ADR-14 Callback de uso único com rota pública mínima]] |
| 2026-12-23 | Conversas do assistente gravadas e aplicação única | Conversa persistida no SQLite com alvo (criar ou automação); estado da proposta; aplicar é atômico e só uma vez; tela própria na sidebar | RN-I14 a RN-I21, [[ADR-15 Conversas do assistente gravadas e aplicação única]] |

## Próximos passos
- [ ] Revisar o protótipo e ajustar regras que surgirem
- [x] Definir stack e arquitetura — ver [[MOC Arquitetura]]
- [ ] Criar o esqueleto do monorepo conforme [[Monorepo]]
- [ ] Confirmar a versão do .NET (LTS atual) e do React antes do esqueleto
- [x] Definir formato do arquivo de exportação (RN-A16) — ver [[ADR-09 Formato de exportação e importação]]
- [ ] Revisar termos de uso do Claude Code antes de publicar o repositório
