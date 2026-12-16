---
tags: [noctua, visao]
---
# Visão geral e princípios

O **Noctua** permite que uma pessoa crie automações que executam o Claude Code em segundo plano, por agendamento ou em cascata, e entrega o resultado de cada execução como tarefas em um Kanban ou TODO list escolhido por ela.

O nome vem de *Athene noctua*, a coruja: o sistema trabalha de madrugada enquanto o usuário dorme e entrega o resultado pela manhã. Ele identifica tudo o que o sistema produz: branches (`noctua/...`), autoria de tarefas e notificações.

Cada pessoa roda a própria instância, na própria máquina, usando a própria conta do Claude Code. O sistema é open source e não existe versão hospedada. Ver [[Viabilidade e uso da assinatura]].

## O que o usuário pode automatizar
- Pesquisas na internet a cada X tempo ou em horários definidos
- Coleta de dados (web scraping) e atualização de planilhas
- Criação e alteração de arquivos
- Alterações de código em repositório local, com testes e abertura de PR
- Qualquer instrução livre, com permissões liberadas explicitamente
- Tudo isso encadeado em cascata — ver [[Etapas e cascata]]

## Princípios
1. **Local e pessoal.** A instância atende um único dono. Nenhum dado, prompt ou resultado sai da máquina, exceto o que o próprio Claude Code enviar ao executar.
2. **O sistema não gerencia login.** A autenticação é feita pelo usuário diretamente no Claude Code oficial ou por uma chave de API informada por ele. O sistema nunca pede, lê, guarda ou exibe credenciais da conta Claude.
3. **O sistema orquestra, o Claude executa.** O sistema decide quando rodar, com quais instruções, permissões e modelo. O trabalho em si é feito pelo Claude Code.
4. **Toda execução gera retorno visível.** Sucesso, falha, cancelamento ou "nada encontrado" sempre resultam em registro e, quando configurado, em tarefa no destino. Ver [[Execuções e retorno]].
5. **Segurança por padrão.** Uma automação nova começa com o mínimo de permissões. Ver [[Permissões e segurança]].
6. **Nada é publicado automaticamente sem escolha do usuário.** Alterações de código terminam em PR ou branch para revisão, nunca em merge direto.
