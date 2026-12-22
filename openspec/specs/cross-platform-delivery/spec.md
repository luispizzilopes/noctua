# cross-platform-delivery Specification

## Purpose
Garante que o Noctua seja testado, empacotado e documentado para Windows, macOS e Linux.

## Requirements

### Requirement: Testes multiplataforma
A suíte de testes SHALL rodar nos três sistemas, sem depender de `/tmp`, `/Users`, shell script nem `chmod`, usando um CLI falso multiplataforma e pastas temporárias do sistema.

#### Scenario: Suíte no Windows
- **WHEN** a suíte roda no Windows
- **THEN** passa sem testes ignorados por causa do sistema, exceto os que validam recursos exclusivos de outro sistema, que ficam marcados com o motivo

### Requirement: Pacotes por sistema
O sistema SHALL poder ser publicado de forma autocontida para `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64` e `linux-arm64`, em um único processo com o frontend em `wwwroot`.

#### Scenario: Publicação para Windows
- **WHEN** o build é feito para `win-x64`
- **THEN** a pasta publicada contém o executável `.exe`, o frontend em `wwwroot` e roda sem o SDK do .NET instalado

### Requirement: Integração contínua em matriz
O repositório SHALL ter um pipeline que compila e testa backend e frontend em Windows, macOS e Linux a cada alteração.

#### Scenario: Pull request
- **WHEN** um pull request é aberto
- **THEN** o pipeline roda nos três sistemas e a falha em qualquer um impede considerá-lo verde

### Requirement: Documentação e decisão
A documentação SHALL descrever a instalação, os requisitos e as diferenças no Windows, e uma decisão de arquitetura SHALL registrar o mecanismo de iniciar com o sistema escolhido.

#### Scenario: Guia de instalação
- **WHEN** uma pessoa procura como instalar no Windows
- **THEN** encontra requisitos (Claude Code, Git for Windows), passos e como iniciar com o sistema
