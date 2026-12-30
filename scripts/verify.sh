#!/usr/bin/env bash
# Run inside scratch.sh so restore, build and test share one disposable directory.
set -euo pipefail

if (( $# > 1 )) || [[ $# == 1 && $1 != --verbose ]]; then
    echo "Usage: bash scripts/scratch.sh verify [--verbose]" >&2
    exit 2
fi
verbose=$#
results=${VSTestResultsDirectory:?Run via bash scripts/scratch.sh verify}

step() {
    local name=$1 output status=0
    shift
    if (( verbose )); then
        echo "+ $*"
        "$@" || status=$?
    else
        output=$("$@" 2>&1) || status=$?
    fi

    if (( status )); then
        echo "Failed: $name (exit $status)" >&2
        if (( ! verbose )); then
            printf '%s\n' "$output" | tail -n 30 | tail -c 4096 >&2
            echo "Replay: bash scripts/scratch.sh verify --verbose" >&2
        fi
        return "$status"
    fi
    if (( ! verbose )); then
        if [[ $name == scripts && $output =~ Ran\ ([0-9]+)\ tests? ]]; then
            name="${BASH_REMATCH[1]} Python tests"
        fi
        case $name in
            tests) ;; # Print the TRX counts below.
            totals) echo "$output" ;;
            reports) echo "${output#*tests passed. }" ;;
            *) echo "OK $name" ;;
        esac
    fi
}

dotnet=./.dotnet/dotnet
step restore "$dotnet" restore --locked-mode
step diff git diff --check
step scripts python3 -B -m unittest discover -s scripts
step health python3 scripts/code_health.py
step format "$dotnet" format --verify-no-changes --no-restore
step build "$dotnet" build -warnaserror --no-restore

# Failed suites can still produce a useful TRX. Preserve the test exit status.
test_status=0
step tests "$dotnet" test --no-build --settings .github/ci.runsettings --logger trx || test_status=$?
trx=("$results"/*.trx)
totals_status=0
if [[ -f ${trx[0]} ]]; then
    step totals python3 -c '
import sys, xml.etree.ElementTree as ET
counts = ET.parse(sys.argv[1]).find(".//{*}Counters").attrib
print("{passed} passed, {failed} failed, {notExecuted} skipped".format(**counts))
' "${trx[0]}" || totals_status=$?
fi
(( test_status == 0 )) || exit "$test_status"
(( totals_status == 0 )) || exit "$totals_status"
step reports python3 .github/check_results.py "${trx[@]}" "$results"/*/*.cobertura.xml

# Only the first security invocation can remove this empty directory.
mkdir -- "${ArtifactsPath:?}/.verified-build"
ORCHIDESKIT_VERIFY_RUN="$ArtifactsPath" step security python3 scripts/security.py </dev/null
