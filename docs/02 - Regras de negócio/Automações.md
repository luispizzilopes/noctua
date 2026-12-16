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
- **RN-A04.** Uma automação pode ter etiquetas livres para organização e filtro (ex.: "kerdos", "finanças").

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

Relacionado: [[Gatilhos e agendamentos]], [[Etapas e cascata]], [[Registro de decisões]]
