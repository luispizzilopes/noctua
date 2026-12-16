## Why

Usuários querem compartilhar automações prontas ("Pesquisa → Plano → PR") e levar a configuração para outra máquina (RN-A12). Como cada instância é local e as automações podem pedir permissões amplas, a importação precisa ser transparente e segura: nada de segredos, caminhos ou histórico no arquivo, e tudo entra como Rascunho após revisão (RN-A13, RN-A14). O formato do arquivo ainda está em aberto no vault ("Definir formato do arquivo de exportação") e é definido aqui.

## What Changes

- Formato de arquivo `*.noctua.json` versionado (`formatVersion: 1`) com autor, data, e pacote de automações, perfis de modelo e estruturas de quadros (nome e colunas).
- Exportação individual ou em pacote, removendo segredos, histórico, caminhos absolutos e identificadores locais; espaços de trabalho e segredos viram **pendências** nomeadas (RN-A13).
- Importação em duas fases: análise com resumo completo (etapas, instruções, permissões, comandos e sites liberados, modo sem restrições destacado) e confirmação (RN-A14).
- Conflito de nome: criar cópia com novo nome ou substituir gerando nova versão (RN-A15).
- Recusa de arquivos com `formatVersion` mais nova que a suportada (RN-A16).
- Automação importada entra como Rascunho com pendências que bloqueiam a ativação até serem resolvidas.
- Nome de autor configurável nas configurações da instância.

## Capabilities

### New Capabilities
- `automation-portability`: exportação e importação de automações, perfis de modelo e estruturas de quadros.

### Modified Capabilities
(nenhuma)

## Impact

- Application: commands ExportPackage, AnalyzeImport, ConfirmImport, ResolvePendency; módulo `Portability`.
- Domain: `Automation` ganha lista de pendências que entra na validação de ativação.
- `InstanceSettings` ganha `AuthorName` opcional.
- Depende de `add-automation-authoring`.
