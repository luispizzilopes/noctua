#!/usr/bin/env bash
# macOS: dá para clicar duas vezes neste arquivo. Ele abre o Terminal e roda ./uninstall.sh.
cd "$(dirname "$0")" || exit 1
./uninstall.sh "$@"
status=$?
echo
read -r -s -n 1 -p "Pressione qualquer tecla para fechar esta janela. " _
exit $status
