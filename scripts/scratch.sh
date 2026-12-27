#!/usr/bin/env bash
# Run a foreground check from the checkout root. Own only this new directory.
set -euo pipefail

if [[ ! -f Orchideskit.slnx || -L artifacts ]]; then
    echo "Run from the Orchideskit root with a local artifacts directory." >&2
    exit 1
fi
mkdir -p artifacts
run=$(mktemp -d "$PWD/artifacts/run.XXXXXXXX")
trap 'rm -rf -- "$run"' EXIT

# Keep outputs under the solution so the architecture and smoke tests can find it.
ArtifactsPath=$run
if [[ $OSTYPE == msys* || $OSTYPE == cygwin* ]]; then
    ArtifactsPath=$(cygpath -am "$run")
fi
export ArtifactsPath
export VSTestResultsDirectory="$ArtifactsPath/results"
export ORCHIDESKIT_DATA_DIR="$ArtifactsPath/data"

if (( $# == 0 )); then
    set -- ./.dotnet/dotnet test
elif [[ $1 == verify ]]; then
    set -- bash scripts/verify.sh "${@:2}"
fi
"$@"
