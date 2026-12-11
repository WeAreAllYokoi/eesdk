# AssetReplacement.cs

Source: `src/EmeraldExpansion.Sdk/Assets/AssetReplacement.cs`. Namespace: `EmeraldExpansion.Sdk.Assets`.

How the game draws a mod's replacement for one of its graphics. A mod doesn't call anything here. It replaces a
graphic by registering a resource under the graphic's key, and this class makes the game use it.
[Graphics](https://github.com/WeAreAllYokoi/eesdk/wiki/Graphics) has the steps.

## `AssetReplacement`

```csharp
public static class AssetReplacement
```

Serves mods' replacements of the game's graphics, at GBA resolution.

A mod replaces a graphic with `mod.Resources.Replace(mod, key, format, read)`. When several mods replace the same key,
the mod higher in the [load order](https://github.com/WeAreAllYokoi/eesdk/wiki/Load-order) wins, and the conflict is logged as a warning.
Replacements are served in one of two ways, depending on whether the graphic is in the
[`GameAssets`](GameAssets.md#gameassets) catalog.

**Graphics in the catalog** (`game:pokemon/...`, `game:item/...`, `game:trainer/...`) are served through the row
that points at them. This happens once, as the game starts: after the content registry has composed every mod's rows,
and before any game code runs. The SDK places a copy of the winning replacement in native memory, in the form the game
reads: LZ77 for a picture the game decompresses, rlfast for an icon from build 41 on, and as it is for anything else.
Then it points the row's member at the copy. A trainer picture's record is copied with its image or palette swapped.
When several rows share a picture, each row's replacement is applied on its own.

**Other graphics** are matched by content key, `game:content/...`, which is a hash of their decoded bytes
(`mod.Resources.ContentKey`). The SDK wraps the game's `DecompressDataWithHeaderWram` and `DecompressDataWithHeaderVram`.
After the game decompresses something, the decoded bytes are hashed. When a mod has claimed that content key, its tiles
are written over the game's. This is only switched on when some mod claims a content key at the start, so it costs
nothing otherwise. A content-key replacement is always read as `gba-4bpp` tiles.

**The size rule.** A replacement is used only when it decodes to exactly the size of what it replaces. So it always
fits the buffer, VRAM area or record that the game prepared for the original. If it doesn't fit, it's refused with a
warning that gives both sizes, and the game's own graphic is used. Nothing is cut down or written past the original.

**Warnings.** Replacements are checked late, and a problem shows up as a warning in the log rather than an exception
in the mod. A catalog graphic's replacement is converted and checked when the game starts. A content-key replacement
is converted and checked the first time the game decompresses matching data, which may be much later, or never. Each
content-key problem is reported once per key. One rare case does stop the start: if a row or trainer record the SDK
must rewrite can't be read where it is, the exception escapes and the game isn't started, with the message described
under [`GraphicsRows`](GraphicsRows.md#graphicsrows).
If a mod is taken away while the game runs, its content-key replacements stop at once. Rows it replaced keep their
copy until the next start, because game state may already point at it. Content-key replacements need the SDK's
built-in mod to be loaded. If it isn't, they're logged as not served.

### `AssetReplacement.Applied`

```csharp
public static IReadOnlyList<(ModKey Key, string Owner)> Applied { get; }
```

What the last start applied to the catalog's graphics: each replaced key and the mod whose replacement won. It's for
diagnostics, and it's empty until the game has started. Content-key replacements aren't listed, since they happen
later, as the game decompresses.

Read-only.

**Example:**

```csharp
foreach (var (key, owner) in AssetReplacement.Applied)
{
    mod.Log.Info($"{key} is drawn from {owner}.");
}
```

### `AssetReplacement.Install(GameAssets, IGameSurface, Action<string>, Action<string>)`

```csharp
public static void Install(GameAssets assets, IGameSurface surface, Action<string> info, Action<string> warn)
```

Arranges for replacements to be served when the game starts. The host calls it once, straight after
[`GameAssets.Install`](GameAssets.md#gameassetsinstallgameapidescriptor-funcstring-uint-readonlymemorybyte-actionstring).
That's after the content registry is installed, so the registry composes its rows first. A mod doesn't call it.

| Parameter | Type | Meaning |
|---|---|---|
| `assets` | `GameAssets` | The catalog to serve replacements for. |
| `surface` | `IGameSurface` | The running game's functions, which the decompression wrap is attached through. |
| `info` | `Action<string>` | Receives a line for each replacement applied. |
| `warn` | `Action<string>` | Receives refused replacements, conflicts between mods, and content-key replacements that can't be served. |

**When it fires:** at the start of the game, as the runtime fixes every table where it is (`Relocations.Freezing`).

**Warnings.** Throws `ArgumentNullException` if `assets` or `surface` is null.
