# automation-portability Specification

## Purpose
Permite exportar e importar automações, perfis de modelo e estruturas de quadros como arquivo portátil, sem levar segredos, histórico ou dados da máquina, e com revisão completa antes de importar.

## Requirements

### Requirement: Exportação individual ou em pacote
O sistema SHALL exportar uma ou mais automações, perfis de modelo e estruturas de quadros (nome e colunas, sem cartões) em um único arquivo JSON com `formatVersion`, nome do autor configurado, data de exportação e versão do Noctua (RN-A12, RN-A16).

#### Scenario: Pacote com automação e perfis usados
- **WHEN** o usuário exporta a automação "Novas features do Kerdos" com a opção de incluir dependências
- **THEN** o arquivo contém a automação, os perfis de modelo usados por ela e a estrutura do quadro de destino

### Requirement: Nada sensível ou local no arquivo
O sistema SHALL não incluir no arquivo valores de segredos, token local, histórico de execuções, tarefas, caminhos absolutos da máquina nem identificadores internos; espaços de trabalho e segredos referenciados viram pendências com o nome e o tipo esperado (RN-A13).

#### Scenario: Etapa com espaço e segredo
- **WHEN** a etapa usa o espaço `~/projetos/kerdos` e a instrução usa `{segredos.GITHUB_TOKEN}`
- **THEN** o arquivo traz uma pendência de espaço "kerdos" do tipo repositório e uma pendência de segredo `GITHUB_TOKEN`, sem o caminho nem o valor

### Requirement: Análise antes de importar
O sistema SHALL analisar o arquivo sem gravar nada e devolver um resumo com: cada automação e suas etapas, instruções completas, permissões pedidas, comandos e sites liberados, integrações MCP, etapas em modo "sem restrições" destacadas, pendências e conflitos de nome (RN-A14).

#### Scenario: Arquivo com modo sem restrições
- **WHEN** o arquivo contém uma etapa em modo "sem restrições"
- **THEN** o resumo destaca a etapa com alerta e a importação mantém a exigência de confirmação dupla para ativá-la

### Requirement: Importação como rascunho
O sistema SHALL criar toda automação importada no estado Rascunho, com as pendências registradas, e SHALL recusar sua ativação enquanto houver pendência não resolvida (RN-A14).

#### Scenario: Ativar com pendência
- **WHEN** o usuário tenta ativar uma automação importada sem escolher o espaço de trabalho pendente
- **THEN** a ativação é recusada citando a pendência

#### Scenario: Resolver pendência
- **WHEN** o usuário associa a pendência "kerdos" a um espaço de trabalho cadastrado do tipo repositório
- **THEN** a pendência some e as etapas passam a usar esse espaço

### Requirement: Conflito de nome
O sistema SHALL perguntar, para cada item cujo nome já exista, se deve criar cópia com novo nome ou substituir o existente; substituir uma automação gera nova versão dela, mantendo histórico (RN-A15).

#### Scenario: Substituir automação existente
- **WHEN** o usuário confirma a importação escolhendo substituir "Pesquisa diária", que está na versão 3
- **THEN** a automação passa para a versão 4 com o conteúdo importado e volta a Rascunho se houver pendências

#### Scenario: Criar cópia
- **WHEN** o usuário escolhe criar cópia com o nome "Pesquisa diária (importada)"
- **THEN** uma nova automação em Rascunho é criada com esse nome

### Requirement: Versão de formato
O sistema SHALL recusar com aviso arquivos cuja `formatVersion` seja mais nova que a suportada pela instância e SHALL aceitar versões anteriores suportadas (RN-A16).

#### Scenario: Arquivo de versão futura
- **WHEN** o usuário importa um arquivo com `formatVersion: 2` numa instância que suporta até 1
- **THEN** a análise é recusada com mensagem pedindo para atualizar o Noctua

### Requirement: Arquivo inválido
O sistema SHALL recusar arquivos malformados ou que não passem nas mesmas validações do cadastro (grafo, gatilhos, nomes), listando os problemas, sem gravar nada.

#### Scenario: Grafo com laço no arquivo
- **WHEN** o arquivo traz uma automação com laço entre etapas
- **THEN** a análise lista o erro e a confirmação não é permitida
