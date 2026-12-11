#!/bin/bash
# Checks that make_script_fixture.sh never runs a python3 from PATH: without PYTHON, or with PYTHON not an absolute path to an
# executable, it must stop with exit 2 and a message naming PYTHON, before it runs anything. A fake python3 first on PATH
# records whether it ran.
#
#   test_make_script_fixture.sh <prepared build tree> [make_script_fixture.sh to test]
#
# Runs where the fixture script runs (WSL). Writes nothing outside a temporary folder. Exit 0 when every case passes.
set -uo pipefail

tree=$1
script=${2:-$(dirname "$(realpath "$0")")/make_script_fixture.sh}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin"
printf '#!/bin/sh\necho ran >> "%s/python3-ran"\ncat > /dev/null\nexit 1\n' "$work" > "$work/bin/python3"
chmod +x "$work/bin/python3"

failures=0
check() { # name, then the PYTHON setting as env arguments
    local name=$1; shift
    rm -f "$work/python3-ran" "$work/out.json"
    env -u PYTHON "$@" PATH="$work/bin:$PATH" bash "$script" "$tree" emerald-expansion-1.17.2-c460a86-admg101-r40 "$work/out.json" event \
        > "$work/stdout" 2> "$work/stderr"
    local code=$? problems=()
    [ "$code" -eq 2 ] || problems+=("exit $code, expected 2")
    grep -q 'PYTHON' "$work/stderr" || problems+=("the message does not name PYTHON")
    [ ! -e "$work/python3-ran" ] || problems+=("python3 from PATH ran")
    [ ! -e "$work/out.json" ] || problems+=("it wrote an output")
    if [ ${#problems[@]} -eq 0 ]; then
        echo "PASS $name: $(head -1 "$work/stderr")"
    else
        echo "FAIL $name: $(IFS=';'; echo "${problems[*]}") (stderr: $(head -c 300 "$work/stderr" | tr '\n' ' '))"
        failures=$((failures + 1))
    fi
}

check "PYTHON unset"
check "PYTHON empty" PYTHON=
check "PYTHON a bare name" PYTHON=python3
check "PYTHON a missing file" PYTHON=/nonexistent/python3
[ "$failures" -eq 0 ] && echo "all cases pass" || echo "$failures cases fail"
exit $((failures > 0))
