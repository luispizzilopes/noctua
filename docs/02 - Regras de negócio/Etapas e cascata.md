---
tags: [noctua, regras]
prefixo: RN-S
---
# Etapas e cascata

Cada etapa é uma instrução livre para o Claude Code; o tipo de ação só define as permissões e o formato de retorno esperados, então o usuário consegue automatizar qualquer tarefa.

## Composição de uma etapa
- **RN-S01.** Toda etapa tem: nome, instrução (prompt), tipo de ação, perfil de modelo ([[Modelos de LLM]]), espaço de trabalho, permissões ([[Permissões e segurança]]), tempo máximo, política de nova tentativa e formato de retorno.
- **RN-S02.** A instrução pode referenciar variáveis da automação, a data e hora da execução e o resultado de qualquer etapa anterior da mesma execução (ex.: `{etapas.pesquisa.resumo}`).
- **RN-S03.** O usuário pode anexar arquivos de contexto fixos a uma etapa (ex.: `docs/visao-do-produto.md`), enviados junto com a instrução.

## Tipos de ação
*(modelos de partida; todos podem ser personalizados)*

| Tipo | O que faz | Permissões padrão | Retorno esperado |
| --- | --- | --- | --- |
| Pesquisa na web | Busca e resume informações | Busca e leitura de páginas | Resumo, itens encontrados, fontes |
| Coleta de dados (web scraping) | Extrai dados estruturados de páginas | Leitura de páginas, escrita no espaço de trabalho | Dados em tabela ou arquivo, fontes |
| Arquivos | Cria, altera ou organiza arquivos em uma pasta | Leitura e escrita no espaço de trabalho | Lista de arquivos criados e alterados |
| Código em repositório | Altera código, roda testes, cria branch e abre PR | Leitura e escrita no repositório, comandos de teste e git | Resumo, branch, link do PR, status dos testes |
| Planejamento | Produz um documento de plano a partir de uma entrada | Leitura; escrita só do arquivo de plano | Plano em texto ou arquivo |
| Script | Roda um script definido pelo usuário, com o Claude interpretando a saída | Execução somente dos comandos listados | Saída do script e interpretação |
| Livre | Qualquer instrução | Nenhuma até o usuário liberar | Resumo em texto |
| E-mail | Envia uma mensagem com o que as etapas anteriores produziram, sem Claude ([[E-mail]], RN-D14) | Nenhuma | Assunto e destinatários |
| HTTP | Envia uma requisição a um serviço externo, sem Claude ([[Etapas HTTP]], RN-H01) | Nenhuma (destino sujeito à allowlist da instância) | `status`, `cabecalhos`, `corpo`, `duracao_ms` |

## Cascata entre etapas
1. **RN-S04.** As etapas formam um fluxo ordenado, que pode ter ramificações (RN-S14) e repetições (RN-S17); a saída de cada etapa fica disponível para todas as seguintes.
2. **RN-S05.** Cada ligação pode ter uma **condição** sobre o resultado anterior: status (sucesso, falha, "nada encontrado"), um campo do retorno (ex.: `relevancia >= 7`) ou uma pergunta em linguagem natural avaliada pelo Claude.
3. **RN-S06.** Se a condição for falsa, a execução termina como **Concluída sem ação**, com o motivo registrado. Não conta como falha.
4. **RN-S07.** Cada ligação pode ter um **atraso** ("esperar 30 min") ou um **horário de início** ("começar às 02:00"). Se o horário já passou, a próxima etapa começa imediatamente.
5. **RN-S08.** Cada ligação pode exigir **aprovação manual**: a execução pausa em "Aguardando aprovação", cria uma tarefa no destino e só segue quando o usuário aprova. O usuário pode editar a saída da etapa anterior antes de aprovar.
6. **RN-S09.** Uma aprovação pendente expira no prazo configurado (padrão: 24 h); ao expirar, a execução termina como "Expirada", a menos que a ligação defina outra ação ao expirar (RN-S26).
7. **RN-S10.** Uma etapa pode ser marcada como **opcional**: se falhar, a execução continua e o resultado registra a falha parcial.
8. **RN-S11.** Automações diferentes podem ser encadeadas por gatilho encadeado. O sistema impede ciclos (A dispara B que dispara A) ao salvar.

## Ramificações
- **RN-S14.** Uma etapa pode ter várias saídas, cada uma com sua condição e etapa de destino (ex.: relevância ≥ 7 → "Plano"; 4–6 → "Registrar ideia"; abaixo de 4 → encerrar).
- **RN-S15.** As condições são avaliadas na ordem definida pelo usuário e a primeira verdadeira é seguida. Uma saída "caso contrário" é opcional; sem ela e sem condição verdadeira, aplica-se RN-S06.
- **RN-S16.** Ramos podem voltar a se juntar em uma etapa comum. Laços (voltar para etapa anterior) não são permitidos; o sistema bloqueia ao salvar.

## Repetição por item
- **RN-S17.** Uma etapa pode **repetir para cada item** de uma lista retornada por etapa anterior. Cada item vira uma sub-execução com `{item}` disponível na instrução.
- **RN-S18.** As repetições rodam uma de cada vez, na ordem da lista. Máximo de itens por execução configurável (padrão: 5); excedentes aparecem no resultado como "não processados".
- **RN-S19.** As etapas seguintes podem ficar dentro da repetição (ex.: um PR por feature) ou depois dela, recebendo a lista de resultados de todos os itens.
- **RN-S20.** A falha de um item não interrompe os demais. "Concluída com falhas" se ao menos um falhar e outro tiver sucesso; "Falhou" se todos falharem.
- **RN-S21.** Em repositórios, cada item usa sua própria branch (`noctua/<automação>/<data>-<item>`). Numa execução retomada (RN-E14), a etapa refeita ganha o sufixo `-r<N>` (`-r2`, `-r3`…).

## Rejeição de aprovação
- **RN-S22.** Ao rejeitar uma aprovação, o usuário escolhe entre **encerrar** e **pedir para refazer**.
- **RN-S23.** Encerrar termina a execução como "Rejeitada", com motivo opcional. Não conta como falha para RN-E07.
- **RN-S24.** Pedir para refazer exige um comentário. A etapa anterior roda de novo com a saída original e o comentário como contexto, e a aprovação é pedida outra vez.
- **RN-S25.** Uma etapa pode ser refeita no máximo 3 vezes por execução (configurável). Todas as versões da saída ficam no histórico.

## Política de aprovação
- **RN-S26.** Cada ligação com aprovação define a **ação ao expirar**: **expirar** (padrão, RN-S09) ou **seguir automaticamente**. Ao seguir, a aprovação é dada sozinha, a execução volta à fila e o histórico registra "aprovada automaticamente", com o motivo "prazo vencido" e sem usuário.
- **RN-S27.** "Seguir automaticamente" só vale quando a etapa de destino **não tem efeito externo**: sem escrever ou apagar arquivos, sem comandos, sem enviar código ou abrir PR, sem integrações, sem enviar e-mail e fora do modo "sem restrições". Pesquisa e leitura na web continuam permitidas. A regra é conferida ao salvar e de novo ao ativar; os tipos Planejamento, Arquivos, Coleta de dados e Código escrevem por padrão e, por isso, não podem seguir sozinhos.
- **RN-S28.** O usuário pode **prorrogar** o prazo de uma aprovação pendente, de 1 minuto a 30 dias por vez, até o limite de prorrogações da ligação (padrão 3, de 0 a 10). Prorrogar um prazo já vencido conta a partir do momento da prorrogação, e o aviso de 1 h antes é reenviado para o novo prazo. Aprovação já decidida não pode ser prorrogada.
- **RN-S29.** Junto de cada aprovação pendente, o sistema mostra o **resumo de efeitos** da etapa que será liberada: permissões efetivas, comandos e sites liberados, integrações, espaço de trabalho, se repete por item e se está sem restrições.
- A política copiada na aprovação vale até o fim dela; mudar a ligação gera nova versão da automação e não afeta execuções em andamento (RN-A08, RN-A09).

## Saída estruturada
- **RN-S12.** Toda etapa termina com um retorno padronizado: status, resumo curto (até 280 caracteres), conteúdo completo, lista de artefatos (arquivos, links, PRs) e, opcionalmente, campos definidos pelo usuário.
- **RN-S13.** Quando a etapa define campos de retorno (ex.: `features: lista`, `relevancia: 0–10`), o sistema pede ao Claude esse formato e valida. Retorno fora do formato gera nova tentativa; persistindo, a etapa falha com "retorno inválido".

Relacionado: [[Exemplo - Novas features do Kerdos]], [[Execuções e retorno]], [[Registro de decisões]]
