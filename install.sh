#!/usr/bin/env bash
# Instala o Noctua (macOS e Linux). A lógica fica em scripts/unix/install.sh; veja ./install.sh --help.
exec "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/scripts/unix/install.sh" "$@"
