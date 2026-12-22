## ADDED Requirements

### Requirement: Etapa HTTP na exportação e na importação
O sistema SHALL incluir a definição das etapas HTTP na exportação (método, URL, headers, query, body, critério de sucesso, limites, campos de retorno e as referências `{segredos.NOME}` por nome), SHALL nunca incluir valores de segredo, e SHALL, na importação, avisar sobre segredos ausentes na instância e sobre hosts fora da allowlist, bloqueando apenas a ativação (RN-H15, RN-D15).

#### Scenario: Exportar com segredo
- **WHEN** o usuário exporta uma automação cujo header usa `{segredos.API_TOKEN}`
- **THEN** o arquivo contém a referência `{segredos.API_TOKEN}` e nenhum valor do segredo

#### Scenario: Importar sem o segredo
- **WHEN** o usuário importa a automação em uma instância sem o segredo `API_TOKEN`
- **THEN** a automação entra como rascunho, a análise avisa do segredo ausente e a ativação fica bloqueada até ele ser cadastrado

#### Scenario: Importar com host fora da allowlist
- **WHEN** a automação importada chama um host interno que não está na allowlist
- **THEN** a análise avisa que o destino ficará bloqueado e a automação não altera a allowlist da instância
