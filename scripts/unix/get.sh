#!/usr/bin/env bash
# Baixa o instalador do Noctua e o executa. Uso:   curl -fsSL https://raw.githubusercontent.com/luispizzilopes/noctua/main/scripts/unix/get.sh | bash
# Repassa os argumentos ao install.sh:              ... | bash -s -- --yes
set -euo pipefail
tmp="$(mktemp -d -t noctua-get.XXXXXX)"
trap 'rm -rf "$tmp"' EXIT
curl -fsSL https://github.com/luispizzilopes/noctua/archive/refs/heads/main.tar.gz | tar -xz -C "$tmp" --strip-components=1
"$tmp/install.sh" "$@"
