Every mod has a `mod.json` at its root: who it is, which game it's for, and how it fits with other mods. The host reads it
before it loads any code, so everything here is checked before your mod runs. A mod's code reads its own identity back
through [`Mod.Manifest`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModManifest.md#imodmanifest).

```json
{
  "id": "route-rain",
  "game_id": "emerald-expansion",
  "display_name": "Route Rain",
  "version": "1.0.0",
  "authors": ["You"],
  "minimum_recomp_version": "0.1.0",
  "dependencies": ["emerald-expansion-sdk:^0.2.0"]
}
```

## Required

| Field | What it is |
|---|---|
| `id` | What other mods call this one. If your mod has code, its assembly has to be `id.dll`. Content and scripts your mod defines are keyed with it. An ID is 1 to 128 letters, digits, dots (`.`), hyphens (`-`) and underscores (`_`), starting with a letter or digit. Use lowercase only: keys and the Exchange don't take capital letters. Two mods whose IDs differ only in capitals can't be installed together, because their settings files would have the same name on Windows. |
| `game_id` | The ID of the game the mod is for, such as `emerald-expansion`. The host loads it only for that game, or for a game of the same family. |
| `display_name` | The mod's name, as the player sees it. |
| `version` | The mod's version: `major.minor.patch`, optionally followed by `-` and a pre-release label. See [`SemanticVersion`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/SemanticVersion.md). |
| `authors` | Who made the mod. |
| `minimum_recomp_version` | The oldest version of the host the mod works with. |

## Optional

| Field | What it is | Default |
|---|---|---|
| `short_description` | A line about the mod, for a list of mods. | empty |
| `description` | What the mod does, at length. | empty |
| `enabled_by_default` | Whether the mod starts out on when the player first adds it. | `true` |
| `dependencies` | Mods that have to load before this one. Each is `id`; `id:version` for a minimum version; or `id:range`, such as `id:^1.2.0`, for a range of versions. While this mod is on, they load too, even if the player has switched them off. The mods in `patches` are dependencies too, so you don't have to list them twice. | none |
| `optional_dependencies` | Mods that load before this one if the player has them. Their versions aren't checked, unless you give a range like `id:^1.2.0`. Then a version outside it is an error, and on the native host, which stops on any mod error, the game won't start until the player changes one of the two mods. | none |
| `conflicts` | Mods this one can't be used with, each as `id`, or with a version or range as in `dependencies` if only some of their versions are a problem. If the player has one of them on, that's an error, and on the native host, which stops on any mod error, the game won't start until the player turns one of them off. | none |
| `patches` | The mods this one is a patch for: it always sits directly above the highest of them. A patch whose mods aren't installed stays where the player puts it, and while it's on, the native host won't start the game until those mods are installed. See [patches](Patch-based-compatibility). | none |
| `load_above` | Mods this one should be above in the player's list, if the player has them, each as an ID (a version after it is ignored). It's only a hint: it places the mod when the player first adds it, and when the player asks for its recommended place. The player can still move it anywhere. See [load order](Load-order#where-a-new-mod-goes). | none |
| `load_below` | Mods this one should be below in the player's list, if the player has them: a hint like `load_above`. | none |
| `requires` | What the mod needs from the running build: capabilities, functions, symbols, fields and constants. The game checks it before it starts and refuses a mod whose requirement it can't meet, naming the item. See [mod lifecycle](Mod-lifecycle). | nothing |
| `config_schema` | The settings the player can change in the launcher. See [Settings](#settings). | no settings |

## Settings

The settings the player can change go in a list under `options` in the `config_schema` key. Each option has an `id`, a
`name` and a `type` (`enum`, `number` or `string`). It can also have a `description`, the `options` of an enum, a number's
`min`, `max`, `step`, `precision` and `percent`, and a `default`. The type's case doesn't matter: the game and ADMG
Exchange's inspection both read `enum`, `Enum` and `ENUM` as one type. Your mod reads the player's values through
[`Mod.Settings`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModSettings.md#imodsettings).

```json
"config_schema": {
  "options": [
    { "id": "difficulty", "name": "Difficulty", "type": "enum", "options": ["Normal", "Hard"], "default": "Normal" }
  ]
}
```
