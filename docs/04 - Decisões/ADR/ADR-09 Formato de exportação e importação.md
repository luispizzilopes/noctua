---
tipo: adr
numero: 9
status: aceita
tags: [adr]
---
# ADR-09 — Formato de exportação e importação (`.noctua.json`)

> [!info] Status: aceita

## Contexto
Automações, perfis de modelo e estruturas de quadros precisam ser compartilhados e levados para outra máquina (RN-A12). Cada instância é local e as automações pedem permissões amplas; por isso o arquivo não pode carregar segredos, histórico nem dados da máquina (RN-A13) e a importação precisa ser transparente (RN-A14). Este ADR fecha o item "Definir formato do arquivo de exportação" do [[Registro de decisões]].

## Decisão
Arquivo JSON UTF-8 com extensão `.noctua.json`, até **5 MB**, nomes em camelCase e enums como texto. A `formatVersion` da instância é **4** (RN-A16); a versão 2 acrescentou `definition.folder` (caminho relativo da pasta, até 3 níveis, RN-A17) e a versão 3 acrescentou `definition.steps[].http` (a requisição da etapa HTTP, com as referências `{segredos.NOME}` por nome e nunca valores, RN-H15). a versão 4 acrescentou `definition.steps[].polling` (requisição inicial, consulta, condições, intervalo, prazo e limites da etapa de polling, sem o histórico das consultas, RN-H28). As versões 1, 2 e 3 continuam sendo lidas sem conversão.

```json
{
  "formatVersion": 2,
  "noctuaVersion": "0.1.0",
  "author": "Nome configurado na instância",
  "exportedAt": "2026-12-16T15:00:00Z",
  "automations": [
    {
      "name": "Novas features do Kerdos",
      "definition": {
        "description": "...", "tags": ["kerdos"], "folder": "Projetos/Kerdos", "variables": [{ "name": "app", "defaultValue": "Kerdos" }],
        "modelProfile": "Profundo",
        "destination": { "kind": "Board", "name": "Kerdos" },
        "settings": { "entryColumns": [{ "state": "Failed", "column": "Problemas" }] },
        "steps": [{ "key": "implementar", "name": "Implementar", "instruction": "...", "actionType": "Code",
                    "workspace": "Kerdos", "permissions": { "...": "..." }, "links": [{ "to": "resumo" }] }],
        "triggers": [{ "schedule": { "type": "Manual" } }]
      },
      "pendencies": [
        { "kind": "Workspace", "key": "Kerdos", "expects": "Repository", "steps": ["implementar"] },
        { "kind": "Secret", "key": "GITHUB_TOKEN", "steps": ["implementar"] }
      ]
    }
  ],
  "modelProfiles": [{ "name": "Profundo", "model": "opus", "effort": "High", "maxTurns": 60, "fallbackModel": "sonnet" }],
  "boards": [{ "name": "Kerdos", "columns": ["A fazer", "Para revisar", "Problemas", "Concluído"] }]
}
```

### O que entra e o que não entra
- **Entram:** a definição da automação (etapas, ligações, gatilhos, variáveis, configurações), perfis de modelo e a estrutura dos quadros (nome e colunas).
- **Nunca entram:** valores de segredos, token local, histórico de execuções, tarefas, cartões, identificadores internos (nem das automações, nem das etapas, nem dos gatilhos) e caminhos da máquina.
- **Identificadores viram nomes:** perfil de modelo, quadro ou lista de destino, coluna de entrada e automação de origem de um gatilho encadeado são referenciados pelo nome.
- **Espaços de trabalho e segredos viram pendências** nomeadas: o espaço (pelo nome, com o tipo esperado — repositório ou pasta) e cada `{segredos.NOME}` citado nas instruções. Arquivos de contexto saem sempre relativos ao espaço.
- **Valor padrão de variável que seja caminho absoluto é omitido** na exportação (a pessoa informa o dela). Caminhos absolutos escritos dentro de instruções **não** são reescritos; a análise os aponta como aviso.
- **Modo "sem restrições" (RN-P04) não é importado:** o arquivo informa a etapa, a análise a destaca e a etapa entra restrita; para liberar, a pessoa repete a confirmação dupla.

### Importação em duas fases, sem estado no servidor
1. **Análise** (`POST /portability/import/analyze`): lê e valida o arquivo com as mesmas regras do cadastro, **não grava nada** e devolve o resumo completo (etapas, instruções, permissões, comandos e sites liberados, integrações MCP, modo "sem restrições", pendências, conflitos) e o `analysisHash`, o SHA-256 do conteúdo.
2. **Confirmação** (`POST /portability/import/confirm`): recebe o **mesmo arquivo**, o hash e as decisões por conflito; recusa se o hash divergir (a pessoa confirma exatamente o que viu) e grava tudo em um único commit.

Arquivo inválido (JSON malformado, grafo com laço, nomes repetidos, gatilho inválido…) ou de `formatVersion` mais nova que a suportada é recusado na análise, com a lista de problemas e o caminho do campo; nada é gravado.

### Conflitos de nome (RN-A15)
- **Automação:** a pessoa decide por item — criar **cópia** com novo nome ou **substituir** (gera nova versão da existente, mantendo o histórico). Sem decisão, a confirmação é recusada.
- **Perfil de modelo:** por padrão reaproveita o local sem sobrescrever; também aceita cópia ou substituir.
- **Quadro:** por padrão reaproveita o local; também aceita cópia.
- Automação importada entra sempre como **Rascunho**; substituir uma automação existente também a devolve a Rascunho, para que o conteúdo importado só rode depois de revisado e ativado.

### Versões do formato
Arquivos de versão **mais nova** que a da instância são recusados com a orientação de atualizar o Noctua. Versões anteriores suportadas passam por um migrador antes da leitura.

## Consequências
- Arquivos legíveis, revisáveis e versionáveis em git.
- Sem estado de importação a limpar no servidor: o hash garante a revisão.
- A evolução do modelo exige migrador por versão de formato.
- Fora de escopo: assinatura digital do arquivo, catálogo online, exportar tarefas ou histórico.

Relacionado: [[Automações]] (RN-A12 a RN-A16), [[Permissões e segurança]] (RN-P04, RN-P10).
