# Ordem de execução — backend

Ordem de implementação das mudanças em `openspec/changes/`. Cada mudança depende das que aparecem antes dela na coluna **Depende de**. Para aplicar: `/opsx:apply <mudança>`. Depois de concluída e revisada: `/opsx:archive <mudança>`.

## Sequência

| # | Mudança | Entrega | Regras | Depende de | Status |
| --- | --- | --- | --- | --- | --- |
| 1 | `setup-backend-foundation` | Solução .NET, camadas, SQLite/UoW, behaviors, ErrorOr, `IClock`, host em 127.0.0.1:15000 | — | — | [x] |
| 2 | `add-local-instance-access` | Token local `nct_`, autenticação da API e do hub, Host guard, configurações da instância | RN-P09, limites padrão | 1 | [x] |
| 3 | `add-workspaces-and-secrets` | Espaços de trabalho, pastas sensíveis, cofre e mascaramento de segredos | RN-P01–P03, P06, P07, P10 | 2 | [x] |
| 4 | `add-claude-code-runner` | Adaptador do `claude` CLI, stream-json, classificação de falhas, status, CLI falso | RN-M03, M06, M07, E05, E06 | 2 | [x] |
| 5 | `add-model-profiles` | Perfis de modelo, perfil padrão, precedência, reserva | RN-M01–M05, M08 | 4 | [x] |
| 6 | `add-boards-and-todo-lists` | Quadros, colunas, cartões, TODO lists, tarefas manuais, tempo real | RN-K01, K02, K04, K07, K09, K12 | 2 | [x] |
| 7 | `add-automation-authoring` | Automação, etapas, ligações, grafo, permissões, gatilhos declarados, estados, versões | RN-A01–A11, S01–S16, G03, G04, P04 | 3, 5, 6 | [x] |
| 8 | `add-automation-import-export` | Formato `.noctua.json`, exportação, importação com resumo e pendências | RN-A12–A16 | 7 | [x] |
| 9 | `add-run-engine` | Agregado `Run`, admissão, fila, worker, concorrência, cancelamento, reexecução, recuperação | RN-L01–L03, L08, E04, E07–E10, A06, A07, G08, G09 | 7 | [x] |
| 10 | `add-step-execution` | Pipeline da etapa, permissões efetivas, branch/PR, log ao vivo, retorno validado, falhas | RN-S02, S03, S12, S13, P01–P08, P10, E01, E05, E06, L04, M04–M06 | 3, 4, 5, 9 | [x] |
| 11 | `add-cascade-flow` | Condições, ramificações, repetição por item, atrasos, aprovações e rejeição | RN-S04–S10, S14–S25 | 10 | [x] |
| 12 | `add-trigger-scheduling` | Cálculo de ocorrências, disparo, vigência, execuções perdidas, encadeamento | RN-G01–G07, S11 | 9, 11 | [x] |
| 13 | `add-result-delivery` | Resultado final, tarefas por modo, colunas por estado, duplicatas, ações na tarefa | RN-E02, E03, K03, K05–K11 | 6, 11 | [x] |
| 14 | `add-notifications` | Central, tipos, agrupamento, silêncio, alertas do SO, resumo diário | RN-N01–N04, N06–N12 | 12, 13 | [x] |
| 15 | `add-usage-and-retention` | Orçamento, consumo, retenção, serviço do SO, painel inicial | RN-L05–L07, E11, N05 | 14 | [x] |

### Mudanças fora da sequência

Mudanças que não fazem parte da ordem acima. O estado vem do `tasks.md` de cada uma.

| Mudança | Entrega | Tarefas |
| --- | --- | --- |
| `add-automation-assistant` | Assistente que propõe e cria automações a partir de conversa | 22 de 22 |
| `add-windows-support` | Suporte ao Windows (RN-O01–O09), inclusive início com o sistema | 17 de 20; faltam o `FakeClaude` multiplataforma (5.1), a verificação do CI em matriz (5.3) e a validação manual no Windows 11 (5.5) |
| `add-assistant-conversations` | Assistente como tela própria, conversas gravadas, alvo e aplicação única | ver `tasks.md` |
| `add-frontend` | Interface web ([proposta](proposta-frontend.md)) | 44 de 48; ver `tasks.md` |

## Grafo de dependências

```mermaid
flowchart TD
    M1[1. setup-backend-foundation] --> M2[2. add-local-instance-access]
    M2 --> M3[3. add-workspaces-and-secrets]
    M2 --> M4[4. add-claude-code-runner]
    M2 --> M6[6. add-boards-and-todo-lists]
    M4 --> M5[5. add-model-profiles]
    M3 --> M7[7. add-automation-authoring]
    M5 --> M7
    M6 --> M7
    M7 --> M8[8. add-automation-import-export]
    M7 --> M9[9. add-run-engine]
    M9 --> M10[10. add-step-execution]
    M3 --> M10
    M4 --> M10
    M5 --> M10
    M10 --> M11[11. add-cascade-flow]
    M9 --> M12[12. add-trigger-scheduling]
    M11 --> M12
    M11 --> M13[13. add-result-delivery]
    M6 --> M13
    M12 --> M14[14. add-notifications]
    M13 --> M14
    M14 --> M15[15. add-usage-and-retention]
```

## O que pode andar em paralelo

Se houver mais de uma frente de trabalho, estes grupos não dependem entre si:

- Depois da **2**: **3**, **4** e **6**.
- Depois da **7**: **8** e **9** (a 8 não bloqueia nada).
- Depois da **11**: **12** e **13**.

## Marcos

| Marco | Após | O que já funciona |
| --- | --- | --- |
| Base segura | 2 | API local autenticada, configurações da instância |
| Cadastros | 7 | Automações completas salvas e ativadas, sem executar |
| Primeira execução | 10 | "Executar agora" roda etapas lineares com o Claude, log ao vivo e PR |
| Cascata completa | 11 | Exemplo "Novas features do Kerdos" de ponta a ponta |
| Automático | 12 | Gatilhos disparam sozinhos, inclusive após máquina desligada |
| Entrega ao usuário | 14 | Resultados viram tarefas e notificações |
| Versão inicial do backend | 15 | Orçamento, retenção, serviço do SO e painel |

## Checklist por mudança

1. `/opsx:apply <mudança>`
2. `dotnet build` e `dotnet test` verdes
3. Citar os IDs `RN-*` no commit e no PR
4. Marcar o **Status** na tabela acima
5. `/opsx:archive <mudança>` para mover as specs para `openspec/specs/`
