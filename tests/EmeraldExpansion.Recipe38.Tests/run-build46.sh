#!/bin/bash
# Runs every native feature selector of this harness against Emerald Expansion build 46, one process at a time.
# Usage: run-build46.sh [--no-build] [selector-filter-regex]
# The prepared game and its ROM are the ones build 46's profile binds for development (target-profiles/<id>.json in the
# ADMG-101 checkout, read only).
#   EE_R38_NATIVE_SOURCE  required: a build 46 source checkout with its pokeemerald.elf
#   OUT       logs, reports, private saves and user data; a new folder per run (default: logs/build46-harness/run-<time> in the repository),
#             because several tests refuse to overwrite an earlier report
# Writes one line per run to $OUT/summary.txt: <name> exit=<code> <xunit totals> <seconds> s, and the first failure.
REPO=$(cd "$(dirname "$0")/../.." && pwd)
OUT=${OUT:-$REPO/logs/build46-harness/run-$(date +%Y%m%d-%H%M%S)}
[ -e "$OUT/summary.txt" ] && { echo "$OUT already holds a run; choose a new OUT"; exit 1; }
echo "output: $OUT"
mkdir -p "$OUT/logs" "$OUT/reports" "$OUT/work" "$OUT/c-out"
[ -n "$SLANG_BIN" ] && export PATH="$SLANG_BIN:$PATH"  # SLANG_BIN: the pinned shader compiler for the renderer build, when slangc is not already on PATH
cd "$REPO"
if [ "$1" = "--no-build" ]; then shift; else
  export ADMGGodotExport=false  # the tests use the native host's code, not the game window its build exports
  dotnet build tests/EmeraldExpansion.Recipe38.Tests -c Debug -v q > "$OUT/logs/build.log" 2>&1 || { echo "test build failed: $OUT/logs/build.log"; exit 1; }
fi
FILTER=${1:-.}
DLL=tests/EmeraldExpansion.Recipe38.Tests/bin/Debug/net10.0/EmeraldExpansion.Recipe38.Tests.dll
W=$(cygpath -w "$OUT/work"); C=$(cygpath -w "$OUT/c-out"); R=$(cygpath -w "$OUT/reports")
GUIDE=$(cygpath -w "$REPO/tests/EmeraldExpansion.Recipe38.Tests/feature-settings-guide.json")

run() { # name timeout feature [VAR=value ...]
  local name=$1 tmo=$2 feature=$3; shift 3
  echo "$name" | grep -Eq -- "$FILTER" || return 0
  local start=$(date +%s)
  env EE_R38_VERIFY_WORK="$W" EE_R38_VERIFY_FEATURE="$feature" "$@" \
    timeout "$tmo" dotnet $DLL -method '*PreparedSelectorsFishingConsumersAndRecordAdaptersExecuteThroughTheSdk' > "$OUT/logs/$name.log" 2>&1
  local code=$? summary=$(grep -o 'Total: .*' "$OUT/logs/$name.log" | head -1)
  echo "$name exit=$code $summary $(( $(date +%s) - start )) s" | tee -a "$OUT/summary.txt"
  grep -m1 -A6 '\[FAIL\]' "$OUT/logs/$name.log" | sed 's/^/    /' | cut -c1-400 | tee -a "$OUT/summary.txt"
}

# Named selectors (NativePolicyTests' dispatch)
run default 900 ""
for f in config/data-variants config/move-data config/follower-weather-forms config/runtime-table berries/cultivation \
  fishing-chain/additional-shiny-checks-while-fishing dexnav-field-search dexnav-gui-request dexnav-registered-selection \
  dexnav-search-levels enemy-hp-percentage-display gimmicks/mega-evolution battle-gimmicks behaviour-providers map-preview-scene menus/dynamic-multichoice \
  overworld-automatic-encounter overworld-encounter-controls overworld-manual-encounter pokemon-factory shops/dynamic-shop; do
  run "${f//\//_}" 900 "$f"
done
for m in default enabled no-fallback fallback-night; do run time-encounters_$m 900 time-encounters EE_R38_TIME_MODE=$m; done
run feature-binding-save 900 feature-binding-save EE_R38_FEATURE_BINDING_SAVE_REPORT="$R\\feature-binding-save.json"
run summary-party-request 900 summary-party-request
for s in rename relearner nature-colors contest dynamic-types; do
  for e in true false; do
    run summary-party-request_${s}_$e 900 summary-party-request EE_R38_SUMMARY_SCENARIO=$s EE_R38_SUMMARY_EXTRA_ENABLED=$e
  done
done

# Script-native selectors
for f in nameboxes/named-speaker-box nameboxes/npc-trainer-and-pokenav-variants item-descriptions/script-controlled-show-and-hide \
  codes/open-a-code-entry-screen codes/validate-an-entered-code codes/dispatch-a-reward-or-event; do
  run "s_${f//\//_}" 600 "$f"
done
run s_item-descriptions_script-controlled-show-and-hide_OFF 600 item-descriptions/script-controlled-show-and-hide EE_R38_ITEM_DESCRIPTION_MODE=OFF
run s_nameboxes_npc-trainer-and-pokenav-variants_namebox-0 600 nameboxes/npc-trainer-and-pokenav-variants EE_R38_NPC_TRAINER_NAMEBOX=0

# Frame-loop selectors (BucketCFrameHarness)
for f in battle-mechanics/frostbite battle-mechanics/fog-battle-condition random-generation/random-moves-and-balls \
  owe/roamers-outbreaks-and-feebas-spots owe/shiny-presentation-and-protection owe/wander-chase-and-flee owe/watch-approach-or-disappear \
  owe/detection-and-movement-limits vs-seeker/charge-the-vs-seeker vs-seeker/choose-the-rematch-team vs-seeker/reset-after-a-rematch \
  vs-seeker/find-eligible-nearby-trainers vs-seeker/signal-ready-trainers object-palettes/dynamic-overworld-palettes \
  battle-pacing/simultaneous-hp-bar-changes weather/current-and-next-weather weather/custom-weather-cycles \
  weather/map-specific-weather-probabilities outbreaks/define-an-outbreak outbreaks/start-or-choose-an-outbreak-dynamically \
  spots/custom-spot-shapes-and-positions spots/associate-patterns-with-other-species apricorns/define-an-apricorn-tree \
  apricorns/pick-and-count-apricorns apricorns/remember-a-picked-tree apricorns/daily-tree-reset \
  npc-followers/assign-hide-or-dismiss-a-companion npc-followers/follow-across-movement-and-map-changes \
  npc-followers/follower-dialogue-and-scripts npc-followers/companion-as-a-battle-partner \
  debug-field/debug-warp debug-field/inspect-flags-and-variables debug-field/generate-items-pokemon-or-eggs \
  debug-field/trainer-and-randomizer-inspection debug-field/time-and-daily-event-debugging debug-battle/inspect-active-battlers \
  debug-battle/edit-development-battle-state debug-battle/force-a-test-battle-result quickstart/skip-the-ordinary-opening \
  quickstart/choose-starting-location-and-party quickstart/quickstart-development-display visualizer/species-and-appearance-preview \
  visualizer/animation-preview visualizer/background-and-icon-preview regions/hoenn-and-kanto-content \
  regions/region-specific-scripts-and-services regions/safe-regional-context \
  dynamic-trainers/trainer-introduction-and-music dynamic-trainers/face-and-reveal-actions dynamic-trainers/battle-and-rematch-steps \
  dynamic-trainers/healing-and-post-battle-actions dynamic-trainers/compose-and-retain-script-steps battle-types/multi-battles \
  battle-types/one-against-two-battles battle-types/two-against-one-battles slides/opening-battle-message slides/reaction-to-a-hit \
  slides/message-before-a-transformation slides/custom-slide-conditions nameboxes/npc-trainer-and-pokenav-variants \
  dynamic-ai/per-battle-move-scorer dynamic-ai/per-battle-switching-callback dynamic-ai/reset-temporary-ai-behavior \
  start-menu/added-options ai-flags/add-an-ai-behavior custom-moves/two-turn-attacks custom-moves/semi-invulnerable-attack-phases new-game/extended-stores \
  battle-records/recorder; do
  run "c_${f//\//_}" 600 "c-tests/$f" EE_R38_C_OUT="$C"
done
# Trainer AI with the smart-trainer, prediction, 2HKO, HP-aware and ace flags, per-trainer tuning and party scaling,
# against the same battle without them, and the party cut to the player's one Pokémon
for v in max default size; do
  run "c_trainer-ai_max-ai-timing_$v" 900 c-tests/trainer-ai/max-ai-timing EE_R38_C_OUT="$C" EE_R38_TRAINER_AI_VARIANT=$v
done
# First arrival per map section (game.Arrivals): Route 101 warp, camera transition north into Oldale Town and back,
# and Slateport City's ON_FRAME Scott arrival scene delaying FirstArrival until the scene finishes
run "c_arrivals_first-arrival" 900 c-tests/arrivals/first-arrival EE_R38_C_OUT="$C"

# Field-scene selectors (FieldSceneHarness), one process per option variant
for spec in instant-text:flag instant-text:option instant-text:autoscroll instant-text:autoscroll-slow text-speed \
  item-descriptions:always item-descriptions:first-time item-descriptions:off forget-hms:default forget-hms:allowed \
  boxes:latest boxes:gen3 boxes:gen5 boxes:empty-slot npc-followers:on npc-followers:off object-palettes dexnav-levels spots \
  outbreaks fixes random-generation hgss:base hgss:hidden hgss:sorted hgss:dark hgss:decapped hgss:dark-decapped \
  forms:base forms:fusion party-ui:base storage:base storage:summary evolution:base relearner:default relearner:enabled \
  maps:world maps:remove-refused; do
  g=${spec%%:*}; v=""; [ "$spec" != "$g" ] && v=${spec#*:}; name=field_$g${v:+_$v}
  run "$name" 900 "field/$g" EE_R38_FIELD_VARIANT="$v" EE_R38_FIELD_REPORT="$R\\$name.json"
done

# Settings smoke per group (SettingsSmokeNativeTests)
for g in baseline ai battle-mechanics battle-pacing battle-types bindings breeding calculations caps dns fishing-bonuses hgss \
  initial-conditions item-descriptions map-popups nameboxes overworld-mechanics teachable vs-seeker; do
  run "smoke_$g" 1800 "smoke/$g" EE_R38_SETTINGS_GUIDE="$GUIDE" EE_R38_SMOKE_REPORT="$R\\smoke_$g.json"
done
echo "done"