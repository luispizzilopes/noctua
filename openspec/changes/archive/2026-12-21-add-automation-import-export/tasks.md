## 1. Formato e domínio

- [x] 1.1 Definir DTOs do formato v1 e documentar em `docs/04 - Decisões` (ADR do formato de exportação); verificar que o vault marca o item "Definir formato do arquivo de exportação" como concluído
- [x] 1.2 Entidade `AutomationPendency` e regra em `Automation.Activate`; verificar com teste de Domain que pendência bloqueia ativação
- [x] 1.3 `InstanceSettings.AuthorName`, migration `AddAutomationPendencies`; verificar em SQLite real

## 2. Exportação

- [x] 2.1 `ExportPackageQuery` (automações, perfis, quadros, opção de dependências) convertendo ids em nomes e espaços/segredos em pendências; verificar com teste que o JSON não contém caminhos absolutos, valores de segredo nem ids
- [x] 2.2 Endpoint de download com `Content-Disposition`; verificar com teste de integração

## 3. Importação

- [x] 3.1 `AnalyzeImportCommand` com migrador de versão, recusa de versão futura, validações de cadastro e resumo (permissões, comandos, sites, MCPs, sem restrições, pendências, conflitos); verificar com fixtures de arquivo válido, inválido e de versão 2
- [x] 3.2 `ConfirmImportCommand` com `analysisHash` e decisões de conflito (cópia ou substituir com nova versão), tudo em um commit; verificar que hash divergente é recusado e que substituir gera nova versão
- [x] 3.3 `ResolvePendencyCommand`; verificar que após resolver todas a ativação passa
- [x] 3.4 Teste de ida e volta: exportar, importar em instância limpa, resolver pendências e ativar; verificar com teste de integração
