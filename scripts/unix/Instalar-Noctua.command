#!/usr/bin/env bash
# macOS: dê dois cliques. Baixa o instalador e os pacotes prontos; não precisa de Node nem de .NET.
curl -fsSL https://raw.githubusercontent.com/luispizzilopes/noctua/main/scripts/unix/get.sh | bash
status=$?
echo
read -r -s -n 1 -p "Pressione qualquer tecla para fechar esta janela. " _
exit $status
