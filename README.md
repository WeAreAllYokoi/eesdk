# eesdk: the Emerald Expansion SDK

The game SDK plugin for Pokémon Emerald Expansion on [ADMG-101](https://github.com/ADMG-101/admg-101). It teaches the
host the game's data, scripts, maps, graphics and sounds, and Emerald Expansion mods build on it. ADMG-101 loads it
before any mod.

## What's here

| Path | What it is |
|---|---|
| `src/EmeraldExpansion.Sdk/` | The SDK. It builds against the `ADMG101.ModApi` and `ADMG101.Gen3` packages alone, and its build makes the plugin package, `emerald-expansion-sdk.zip`. |
| `src/EmeraldExpansion.Sdk.Plugin/` | The package hosts restore the plugin from: `plugin/emerald-expansion-sdk.zip` and nothing to compile against. |
| `mods/emerald-expansion/sdk-examples/` | Example mods built on the SDK, and the mods the SDK's checks use. |
| `templates/emerald-expansion-mod/` | The template mod authors copy into their own repositories. |
| `wiki/` | The SDK's documentation for mod authors: getting started, guides and how it works. It becomes this repository's [wiki](https://github.com/WeAreAllYokoi/eesdk/wiki). |
| `docs/sdk/reference/` | The API reference. |
| `tools/sdk-docs/` | Writes the generated pages of `docs/sdk/reference/` and checks the pages against the SDK and the contract packages. |
| `tools/sdk-views/` | Writes the SDK's views of the game's structs, `src/EmeraldExpansion.Sdk/Data/*.g.cs`, from the build's API descriptor in ADMG-101. |
| `tools/sdk-scripts/` | Assembles the script builders' test fixtures with a build's own tools. |
| `tools/sdk/` | Makes the example mods' test pictures and sounds, and checks a mod package for bytes copied from a ROM. |
| `tests/` | The SDK's tests, which run it on the ADMG-101 platform. |
| `data/state-layouts/` | The state layouts of the builds the SDK describes, from ADMG-101. |
| `admg-101.ref` | The ADMG-101 commit this repository builds and tests against. |

Comments also name files in the pokeemerald-expansion repository, such as `src/*.c`, `docs/tutorials/` and
`tools/trainerproc`.

## Building

The SDK and the example mods build against the contract packages, `ADMG101.ModApi` and `ADMG101.Gen3`; the tests also
need the platform itself, an ADMG-101 checkout at the commit in `admg-101.ref`.

1. Check out ADMG-101 at that commit, then set `AdmgPlatformRoot` to it. Without it, the build looks for `admg-101/` in
   this repository, where CI puts it.
2. Give NuGet a way into the contract packages' feed, the ADMG-101 organization's GitHub Packages, which is private
   until release. It takes a personal access token (classic) with the `read:packages` scope, from an account that can
   read the packages:

   ```powershell
   $env:ADMG_PACKAGES_USER = '<your GitHub user name>'
   $env:ADMG_PACKAGES_TOKEN = '<the token>'
   ```

3. Build and test:

   ```powershell
   $env:ADMGGodotExport = 'false'   # the real-game tests build ADMG-101's native host, not the game window it exports
   dotnet build eesdk.slnx -c Release
   dotnet test eesdk.slnx -c Release
   ```

After changing the SDK's public API, update its reference pages. CI checks them too:

```powershell
dotnet run --project tools/sdk-docs -c Release -- generate
dotnet run --project tools/sdk-docs -c Release -- check
```

`generate` rewrites the generated pages and the page lists, and adds a skeleton for each new page to write by hand.

When the SDK moves to another Emerald Expansion build, write the data views again:

```powershell
python tools/sdk-views/gen_views.py <ADMG-101 checkout>
```

The render-pass example mods (`pass-check`, `pass-check-broken`) and the renderer the real-game tests build compile their
shaders with `slangc`, from [Slang](https://github.com/shader-slang/slang) 2026.18.3 like CI; put its `bin` folder on
PATH. Tests that need a prepared game skip when it is not on the machine, and say how to make it.

The real-game tests in `tests/EmeraldExpansion.Recipe38.Tests` run through that folder's `run-build46.sh`; `dotnet test`
skips them. Set `EE_R38_NATIVE_SOURCE` to a build 46 source checkout with its `pokeemerald.elf`.

## Releasing

Pushing a tag `v<version>` publishes two packages to the ADMG-101 organization's package feed: `EmeraldExpansion.Sdk`,
which mods compile against, and `EmeraldExpansion.Sdk.Plugin`, which hosts carry. Tag a commit on `main` that CI has
passed. Raise the version in three places together first, `src/EmeraldExpansion.Sdk/EmeraldExpansion.Sdk.csproj`,
`src/EmeraldExpansion.Sdk.Plugin/EmeraldExpansion.Sdk.Plugin.csproj` and `src/EmeraldExpansion.Sdk/mod.json`, so both
packages and the plugin the host loads carry the tag's number (the release workflow stops otherwise). Each release needs
a new version: the feed won't overwrite one it already has.

Mods built against an earlier release run on a later one that their `^` dependency accepts. Such a release may add to
the SDK but not break it: an interface that mods implement may only gain members with a default body. It also keeps the
minor versions of `ADMG101.ModApi` and `ADMG101.Gen3`, which mods are built against too.

## Licence

The SDK, its documentation and its tools are MIT; its tests are GPL-3.0-only; the template and example mods are 0BSD; the
state layouts are CC0 1.0. `LICENSE` lists each part.
