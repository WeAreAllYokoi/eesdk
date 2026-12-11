#!/bin/bash
# Assembles one of the SDK script builders' fixtures with a build's own data pipeline, exactly as the build assembles its
# script data (preproc -s | rewrite_state_operands.py | cpp | preproc -ie | as), links it at a fixed base and writes the bytes
# and script addresses as JSON for EmeraldExpansion.Sdk.Tests.
#
#   make_script_fixture.sh <prepared build tree> <game id> <output.json> [event|battle|natives]
#
# event (the default): script-fixture.s with the includes of data/event_scripts.s, for the event script builder.
# battle: battle-script-fixture.s with the includes of data/battle_scripts_1.s, for the battle script builder.
# natives: script-natives-fixture.s with the includes of data/event_scripts.s, then the build's specials table in a section of
# its own (it names the specials; its function words are not kept), for callnative of game functions and special.
# The output also lists each special's number and whether its macro adds a waitstate, as the assembler set them.
# PYTHON must name the interpreter by absolute path; there is no default, so a bare python3 from PATH is never run.
# The tree is a prepared Emerald Expansion source tree of that build (its tools built). The output holds only the
# fixture's own scripts, encoded with the build's macros and charmap: nothing from the ROM.
set -euo pipefail

if [ -z "${PYTHON:-}" ]; then
    echo "make_script_fixture.sh: set PYTHON to the absolute path of the Python interpreter to run; it does not fall back to python3 on PATH" >&2
    exit 2
fi
if [ "${PYTHON#/}" = "$PYTHON" ] || [ ! -x "$PYTHON" ]; then
    echo "make_script_fixture.sh: PYTHON=$PYTHON is not an absolute path to an executable file" >&2
    exit 2
fi

tree=$(realpath "$1")
game_id=$2
output=$3
kind=${4:-event}
here=$(dirname "$(realpath "$0")")
base=0x02F00000
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

case "$kind" in
    event) source_file=script-fixture.s; data=data/event_scripts.s; entry=FixtureA_Main ;;
    battle) source_file=battle-script-fixture.s; data=data/battle_scripts_1.s; entry=FixtureBattle_Effect ;;
    natives) source_file=script-natives-fixture.s; data=data/event_scripts.s; entry=FixtureN_Main ;;
    *) echo "unknown fixture kind: $kind" >&2; exit 2 ;;
esac

# The includes of the build's script data file before its first label (C headers, then the assembler macros), then the fixture
{
    awk '/::/{exit} {print}' "$tree/$data" | grep -E '^#include '
    awk '/::/{exit} {print}' "$tree/$data" | grep -E '^\s*\.include "(asm/macros\.inc|asm/macros/[a-z_]+\.inc|constants/constants\.inc)"'
    cat "$here/$source_file"
    if [ "$kind" = natives ]; then
        # As data/event_scripts.s does after its scripts: the table that numbers the specials (SPECIAL_<name>)
        printf '\t.section .fixture_specials, "a"\n\t.purgem def_special\n\t.set ALLOCATE_SPECIAL_TABLE, 1\n\t.include "data/specials.inc"\n'
    fi
} > "$work/fixture.s"

cd "$tree"
python=$PYTHON
tools/preproc/preproc -s "$work/fixture.s" charmap.txt \
    | "$python" tools/admg101/rewrite_state_operands.py --source data/admg_sdk_script_fixture.s \
    | arm-none-eabi-cpp -iquote include -Wno-trigraphs -DMODERN=1 -DTESTING=0 -DEMERALD -std=gnu17 -I include - \
    | tools/preproc/preproc -ie "$work/fixture.s" charmap.txt \
    | arm-none-eabi-as -mcpu=arm7tdmi -march=armv4t -meabi=5 --defsym MODERN=1 --defsym EMERALD=1 -o "$work/fixture.o"
if [ "$kind" = natives ]; then
    # The specials table's function words are the only references left open, and that section is not kept: anything else
    # undefined is a fixture mistake
    specials=$(grep -oE '^\s*def_special\s+[A-Za-z0-9_]+' data/specials.inc | awk '{print $2}' | sort -u)
    stray=$(arm-none-eabi-nm -u "$work/fixture.o" | awk '{print $2}' | sort -u | comm -23 - <(echo "$specials"))
    if [ -n "$stray" ]; then echo "fixture refers to undefined symbols: $stray" >&2; exit 1; fi
    arm-none-eabi-ld -Ttext="$base" -e "$entry" --unresolved-symbols=ignore-all -o "$work/fixture.elf" "$work/fixture.o"
else
    arm-none-eabi-ld -Ttext="$base" -e "$entry" -o "$work/fixture.elf" "$work/fixture.o"
fi
arm-none-eabi-objcopy -O binary -j .text "$work/fixture.elf" "$work/fixture.bin"

"$python" - "$work/fixture.elf" "$work/fixture.bin" "$here/$source_file" "$game_id" "$base" "$output" "$tree" "$kind" <<'EOF'
import hashlib, json, subprocess, sys
elf, binary, source, game_id, base, output, tree, kind = sys.argv[1:]
symbols, specials, waits = {}, {}, {}
for line in subprocess.run(["arm-none-eabi-nm", elf], capture_output=True, text=True, check=True).stdout.splitlines():
    parts = line.split()
    if len(parts) == 3 and parts[2].startswith("Fixture"):
        symbols[parts[2]] = int(parts[0], 16)
    elif len(parts) == 3 and parts[2].startswith("SPECIAL_WAITSTATE_"):
        waits[parts[2][len("SPECIAL_WAITSTATE_"):]] = int(parts[0], 16)
    elif len(parts) == 3 and parts[2].startswith("SPECIAL_"):
        specials[parts[2][len("SPECIAL_"):]] = int(parts[0], 16)
data = open(binary, "rb").read()
commit = subprocess.run(["git", "-C", tree, "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip() or None
scripts = ({"fixture-a:main": symbols["FixtureA_Main"], "fixture-b:lib": symbols["FixtureB_Lib"]} if kind == "event"
           else {"fixture-n:main": symbols["FixtureN_Main"]} if kind == "natives"
           else {"battle:effect": symbols["FixtureBattle_Effect"]})
extra = {}
if kind == "natives":
    if not specials or set(specials) != set(waits):
        sys.exit(f"specials table and waitstate flags disagree: {len(specials)} numbered, {len(waits)} flagged")
    extra = {"specials": dict(sorted(specials.items(), key=lambda s: s[1])),
             "waitstateSpecials": sorted(name for name, flag in waits.items() if flag)}
json.dump({
    "format": "admg101-sdk-script-fixture",
    "formatVersion": 1,
    "kind": kind,
    "gameId": game_id,
    "treeCommit": commit,
    "sourceSha256": hashlib.sha256(open(source, "rb").read()).hexdigest(),
    "base": int(base, 16),
    "scripts": scripts,
    "bytes": data.hex(),
    **extra,
}, open(output, "w"), indent=2)
print(f"{output}: {len(data)} bytes, scripts at {', '.join(f'{k} 0x{v:08X}' for k, v in scripts.items())}")
EOF
