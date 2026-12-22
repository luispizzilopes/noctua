---
tags: [noctua, regras]
prefixo: RN-A
---
# Automações

Uma automação só roda quando está **Ativa**, tem pelo menos uma etapa válida, um gatilho e um destino de resultados.

## Cadastro
- **RN-A01.** Toda automação tem nome único na instância, descrição opcional, uma ou mais etapas, um ou mais gatilhos e um destino.
- **RN-A02.** O usuário pode criar do zero, duplicar uma existente ou partir de um modelo pronto (ex.: "Pesquisa diária", "Pesquisa → Plano → PR", "Atualizar planilha").
- **RN-A03.** Variáveis da automação (ex.: `{app}` = "Kerdos", `{repo}` = caminho do repositório) podem ser usadas nas instruções de qualquer etapa e são substituídas no momento da execução.
- **RN-A04.** Uma automação pode ter etiquetas para organização e filtro (ex.: "kerdos", "finanças"). As etiquetas são cadastradas e geridas como descrito em RN-A19 e RN-A20.

## Estados
| Estado | Significado | Gatilhos disparam? |
| --- | --- | --- |
| Rascunho | Em configuração, ainda inválida ou não confirmada | Não |
| Ativa | Pronta e agendada | Sim |
| Pausada | Suspensa pelo usuário; mantém configuração e histórico | Não |
| Suspensa por erro | Pausada automaticamente após falhas seguidas (RN-E07) | Não |
| Arquivada | Fora de uso; só consulta do histórico | Não |

- **RN-A05.** Ao ativar, o sistema valida: instruções preenchidas, espaços de trabalho existentes, modelo disponível, destino existente e gatilhos coerentes. Qualquer falha impede a ativação e mostra o motivo.
- **RN-A06.** Antes da primeira ativação, o usuário pode fazer uma **execução de teste** manual; ela gera resultado normalmente, marcado como "teste".
- **RN-A07.** Pausar não interrompe uma execução em andamento; o usuário escolhe entre deixá-la terminar ou cancelá-la.

## Versionamento
- **RN-A08.** Toda alteração salva em uma automação ativa gera uma nova versão. Cada execução registra a versão que usou.
- **RN-A09.** Alterações não afetam execuções em andamento; valem a partir da próxima.
- **RN-A10.** O usuário pode ver as diferenças entre versões e restaurar uma versão anterior.
- **RN-A11.** Excluir uma automação exige confirmação e pergunta se o histórico de execuções e as tarefas geradas devem ser mantidos.

## Exportação e importação
- **RN-A12.** Automações, perfis de modelo e estruturas de quadros (nome e colunas, sem as tarefas) podem ser exportados como arquivo, individualmente ou em pacote.
- **RN-A13.** O arquivo exportado nunca contém segredos, tokens, histórico de execuções nem caminhos absolutos da máquina. Espaços de trabalho e segredos viram **pendências** a preencher por quem importar.
- **RN-A14.** Ao importar, o sistema mostra um resumo antes de confirmar: etapas, instruções completas, permissões pedidas, comandos e sites liberados. Toda automação importada entra como **Rascunho** e só pode ser ativada depois de resolvidas as pendências.
- **RN-A15.** Se o nome já existir, a importação pergunta se deve criar cópia com novo nome ou substituir (gerando nova versão da existente).
- **RN-A16.** O arquivo traz o autor e a versão do formato. Arquivos de versão de formato mais nova que a da instância são recusados com aviso.

## Organização: pastas, etiquetas e lote
- **RN-A17.** As automações podem ser organizadas em **pastas** de até 3 níveis. O nome da pasta é único dentro da mesma pasta pai, e cada automação fica em no máximo uma pasta ou na raiz. Mover uma pasta leva as subpastas junto e nunca cria ciclo.
- **RN-A18.** Excluir uma pasta exige confirmação com a contagem afetada e **nunca exclui automações**: elas e as subpastas sobem para a pasta pai (ou para a raiz). Ver RN-A11 para excluir automações.
- **RN-A19.** As etiquetas não diferenciam maiúsculas de minúsculas nem espaços nas pontas e têm até 30 caracteres. Digitar uma grafia equivalente a uma etiqueta existente reaproveita a que já existe; o campo oferece autocomplete com as já usadas.
- **RN-A20.** As etiquetas podem ter cor, ser renomeadas e **mescladas** em outra: as automações passam a ter a etiqueta de destino sem duplicar e a de origem deixa de existir. A lista de etiquetas mostra quantas automações usam cada uma.
- **RN-A21.** O usuário pode **ativar, pausar, mover de pasta e etiquetar em lote**, sobre uma seleção, uma pasta (com subpastas) ou uma etiqueta. O sistema pede confirmação com a contagem e mostra o resultado de cada automação: a falha de uma não impede as demais, a ativação respeita a validação da RN-A05 e pausar não interrompe execuções em andamento (RN-A07). Não há exclusão em lote.
- **RN-A22.** A lista de automações e o histórico de execuções filtram por pasta (incluindo as subpastas) e por etiqueta, combinados com os filtros de estado e período (RN-E10).
- Mover de pasta não gera versão (RN-A08), porque a pasta não faz parte da definição; adicionar ou remover etiqueta em automação já ativada gera, como qualquer alteração da definição. Pastas e etiquetas não afetam execução, gatilhos nem permissões.
- A exportação leva a etiqueta pelo nome e a pasta como caminho relativo (`Projetos/Kerdos`), e a importação mostra no resumo as pastas que serão criadas, reaproveitando as existentes pelo caminho. Importar nunca move de pasta uma automação que já existe (RN-A12 a RN-A16).

Relacionado: [[Gatilhos e agendamentos]], [[Etapas e cascata]], [[Registro de decisões]]
