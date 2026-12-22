## 1. Domínio

- [ ] 1.1 Confirmar como as etiquetas são guardadas hoje e definir o mapeamento para `Tag`; verificar listando os dados de uma base de desenvolvimento
- [ ] 1.2 Agregado `Folder` (nome único por pai, profundidade 3, sem ciclos, `Path` materializado, `Move`); verificar com testes de cada regra e de recálculo de descendentes
- [ ] 1.3 `TagName.Create` e entidade `Tag`; verificar normalização, limite de 30 caracteres e unificação de grafias
- [ ] 1.4 `Automation.FolderId?` e operações de etiqueta; verificar que mover e etiquetar geram nova versão apenas quando a regra de versionamento exigir (RN-A08)

## 2. Aplicação

- [ ] 2.1 Commands de pasta (criar, renomear, mover, excluir com reparentamento) e `ListFoldersQuery` em árvore; verificar exclusão com 4 automações e subpastas
- [ ] 2.2 Commands de etiqueta (definir cor, renomear, mesclar) e `ListTagsQuery` com contagem; verificar que mesclar não duplica relações
- [ ] 2.3 `BulkAutomationCommand` (ativar, pausar, mover, etiquetar) por seleção, pasta ou etiqueta, com resultado por automação e um `CommitAsync`; verificar ativação parcial e que execuções em andamento não são interrompidas
- [ ] 2.4 Filtros por pasta (com subpastas) e etiqueta em `ListAutomationsQuery` e `ListRunsQuery`; verificar combinação com estado e período

## 3. Persistência e importação

- [ ] 3.1 Migration `AddFoldersAndTags` convertendo etiquetas existentes; verificar em SQLite real com grafias repetidas
- [ ] 3.2 Pasta e etiquetas no arquivo de exportação e no resumo da importação, com subida da versão do formato; verificar importação com pasta nova e com pasta existente
- [ ] 3.3 Índices por `Path` e `NormalizedName`; verificar plano de consulta nos filtros

## 4. API

- [ ] 4.1 Rotas `/folders`, `/tags` e `/automations/bulk` em controllers finos; verificar no Swagger e códigos 400, 404 e 409

## 5. Frontend

- [ ] 5.1 Árvore de pastas na lista de automações com arrastar para mover; verificar limite de profundidade e exclusão com confirmação
- [ ] 5.2 Seletor de etiquetas com autocomplete e cor; verificar que grafia equivalente reaproveita a existente
- [ ] 5.3 Gestão de etiquetas em Configurações (renomear, mesclar, cor, contagem); verificar com `extractApiError`
- [ ] 5.4 Barra de ações em lote com resultado por automação; verificar ativação parcial
- [ ] 5.5 Filtros por pasta no histórico de execuções; verificar combinação com etiqueta e estado

## 6. Documentação e ponta a ponta

- [ ] 6.1 Ampliar RN-A04 e registrar RN-A17 a RN-A22 em `Automações.md`, e a decisão no `Registro de decisões`
- [ ] 6.2 Teste de integração: criar pastas, importar pacote com pasta, pausar a pasta em lote e filtrar o histórico; verificar o resultado em SQLite real
