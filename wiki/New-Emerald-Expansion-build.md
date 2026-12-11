How a new build of the Emerald Expansion fork becomes a recipe in ADMG-101. The game side (merging upstream, building,
the configuration gates) is in the fork: `WeAreAllYokoi/pokeemerald-expansion`, `tools/admg101/UPSTREAM-MERGE.md` and
`tools/admg101/BUILDING.md`.

## Tools

- The fork's `tools/admg101`: the configuration audit and router, the variant measurement, the symbol export, the
  asm layout probe, the capacity audit and the dispatch check.
- ADMG-101's `tools/recipe`: the configuration inventory (set `ADMG_GAME_TOOLS` to the fork's `tools/admg101`), the
  recompiler config derivation (`derive_recomp_config.py`, with `scripts/target_elf.py`) and registry seeding.
- ADMG-101's `tools/sdk-layout` (the API descriptor), `tools/sdk-audit` and `tools/mapping-ingest`.

## Steps

Paths and commands are ADMG-101's, run from its checkout, unless a step says otherwise.

1. The game: the fork's gates pass and the ROM builds (`UPSTREAM-MERGE.md`).
2. The configuration inventory passes against the new source, with the previous build's status counts and no
   half-applied option that `config-inventory-accepted.json` doesn't list with a reason. Each build has its own folder
   under `target-sources/emerald-expansion/`; start the new one as a copy of the previous build's, then regenerate its
   report with `--emit` and check it (`EESDK_ROOT` is an SDK checkout):

   ```bash
   EESDK_ROOT=<eesdk> ADMG_GAME_TOOLS=<fork>/tools/admg101 python3 -B tools/recipe/inventory_r38_config.py <fork> --build admg101-r46 --check
   ```

3. Recipe inputs from the build, under `target-recipes/<game id>/`: `symbols.json.gz`, gzipped from what
   `admgsym_to_symbols.py` writes from the ROM's embedded symbol table, and the recompiler config, derived from the
   previous recipe's (`derive_recomp_config.py`) and put in its committed form by `commit_recomp_config.py`. Name a
   Thumb function whose jump table the previous recipe doesn't list with `--add-thumb` (`--add` for ARM code), and a
   new startup or IWRAM ARM function whose symbol has no type or size with `--add-manual`. An extended ROM's jump
   tables can lie past the cartridge; the derivation reads them there too.
4. The hooks: run `tools/sdk-audit` on the new build. A function the compiler newly inlines no longer reaches the SDK's hook.
   Compare the prototypes and the sizes of the symbols the SDK names with the previous build's: a hook reads its arguments
   by position and the SDK reads some symbols at a fixed width, so a change gives wrong values rather than an error.
5. The API descriptor and the config variants it carries (`tools/sdk-layout`, the fork's
   `extract_r38_config_variants.py`), and the SDK's data views, written again from the descriptor (this repository's
   `tools/sdk-views`). Then run step 2's `--emit` and `--check` again.
6. The target profile and the patched ROM's SHA-1; the build table in [Versions](Versions). **Features carried over**:
   make the profile with `python -I tools/recipe/new_profile.py <previous profile> --game-id … --rom-sha1 … --revision
   … --display-name … --function-count … --ram-function-count …`, never by hand. It changes only the build-specific
   fields and carries every feature section over (widescreen, scene, adapters, receipt presses, patch aliases,
   additional functions, synthetic ROM code, known limitations), and lists the previous build's addresses to check:
   widescreen and scene read the new build's own symbols by name and keep an address only for a name the build doesn't
   carry. `ProfileFeatureParityTests` fails if the newest build lacks a feature its previous build had, unless
   `target-profiles/parity/dropped-features.json` lists it with a reason, and pins the games with widescreen. It
   compares profiles that are both in the repository, so run it before deleting the previous build's. Add the build's
   state layout, and the build itself to the catalog's `builds` as `latest` (see [installed
   games](https://github.com/ADMG-101/ADMG-101/wiki/Installed-games#released-recipes-are-kept)).
7. The tests, which find the prepared assembly and ROM through the new build's profile development binding (see
   [target profiles](https://github.com/ADMG-101/ADMG-101/wiki/Native-gameplay-host#target-profiles-and-adapters)).
   The native suite covers ADMG-101's features. Upstream's own suite (about 6,500 tests, mostly battle rules) runs
   natively, in ADMG-101's runtime: see "Running upstream's tests" in the fork's `BUILDING.md`. It can't run in mGBA,
   which has no memory at 0x10000000. Run the SDK verification too (`scripts/sdk/Invoke-SdkVerificationMatrix.ps1`), and
   record a build that passes in `target-profiles/api-descriptors/validated.json`.
8. A link battle between two players, fought to the end. A build can pass every other check and still hang every link
   battle, as build 41 did, because none of the other steps plays one.
