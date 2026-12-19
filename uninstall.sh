#!/usr/bin/env bash
# Remove o Noctua (macOS e Linux). A lógica fica em scripts/unix/uninstall.sh; veja ./uninstall.sh --help.
exec "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/scripts/unix/uninstall.sh" "$@"
