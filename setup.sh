#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

if ! ./.dotnet/dotnet --version >/dev/null 2>&1; then
    mkdir -p .dotnet
    curl -fsSL --retry 3 -o .dotnet/dotnet-install.sh \
        https://raw.githubusercontent.com/dotnet/install-scripts/ee83f9c42135205be4e0503bd472b6f99c9b7d51/src/dotnet-install.sh
    bash .dotnet/dotnet-install.sh --jsonfile global.json --install-dir "$PWD/.dotnet" --no-path
fi

./.dotnet/dotnet restore --locked-mode
