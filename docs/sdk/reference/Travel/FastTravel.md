# FastTravel.cs

Source: `src/EmeraldExpansion.Sdk/Travel/FastTravel.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

Fast-travel Captains and ticket items for your mod. Get the service from
[`ExpansionGame.FastTravel`](../ExpansionGame.Travel.md#expansiongamefasttravel).

## `FastTravel`

```csharp
public sealed class FastTravel
```

Adds ticket items and fast-travel Captain NPCs while your mod loads. Each Captain is placed on their map with a script
that evaluates each destination's gate, sells a ticket when priced, opens the destination menu with every currently open
destination plus `CANCEL`, consumes the ticket on boarding, and either warps the player directly to the chosen
[`TravelDestination.LandsAt`](TravelDestination.md#traveldestinationlandsat) spot or plays the configured
[`ITravelJourney`](ITravelJourney.md#itraveljourney) take-off and arrival around the warp.

**Example:**

```csharp
var ticket = game.FastTravel.AddTicket("balloon-ticket", "BALLOON TICKET", "A ticket for a hot-air balloon ride.");
game.FastTravel.AddCaptain(new TravelCaptain
{
    Name = "lilycove",
    Spot = new TravelSpot(ContentRef.Base("MAP_LILYCOVE_CITY"), 20, 12),
    Price = 500,
    Ticket = ticket,
    Destinations =
    [
        new TravelDestination
        {
            Name = "vermilion",
            MenuName = "VERMILION CITY",
            LandsAt = new TravelSpot(ContentRef.Base("MAP_VERMILION_CITY"), 18, 22),
        },
    ],
});
```

### `FastTravel.AddTicket(string, string, string)`

```csharp
public ContentRef AddTicket(string name, string displayName, string description)
```

Adds a key-item ticket copied from `ITEM_SS_TICKET` (its bag pocket, icon and no field use) with your own display name
and description. Call while your mod loads.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The item's content name (`your-mod-id:name`). |
| `displayName` | `string` | The name shown in the bag and in `{TICKET}` dialogue; case is kept as given. |
| `description` | `string` | The bag description text. |

**Returns:** a reference to the added ticket item, for [`TravelCaptain.Ticket`](TravelCaptain.md#travelcaptainticket).

**Warnings.** Throws `ArgumentNullException` if any argument is null, and `ArgumentException` if any argument is empty
or white space.

### `FastTravel.AddCaptain(TravelCaptain)`

```csharp
public void AddCaptain(TravelCaptain captain)
```

Adds a fast-travel Captain NPC while your mod loads: defines their script and patches them onto
[`TravelCaptain.Spot`](TravelCaptain.md#travelcaptainspot)'s map at once.

| Parameter | Type | Meaning |
|---|---|---|
| `captain` | `TravelCaptain` | The Captain to add. See [`TravelCaptain`](TravelCaptain.md#travelcaptain). |

**Warnings.**

- Throws `ArgumentNullException` if `captain` is null.
- Throws `ArgumentException` if `Name` or a destination's `Name` is invalid or duplicated; `MenuName` is empty or over
  16 characters; `Price` is above 0 without a `Ticket`; a map, `Graphics` or `Ticket` reference is empty; `Lines` or
  `Destinations` is null; a formatted line in `Lines` encodes to more than 900 bytes (leaving room for placeholder
  expansion into `gStringVar4`); or another Captain in this mod already stands on `Spot` or uses `LocalId` on that map.
- Throws `ArgumentOutOfRangeException` if `Destinations` does not have 1 to 8 entries, `LocalId` is outside 0 to 239 or
  is 127 (`LOCALID_CAMERA`), a coordinate is negative, `Facing` is not a valid value, or a destination's `Opens` is a
  `TravelGate.Flag` whose flag ID the game refuses.
- Throws `KeyNotFoundException` if a destination's `Opens` is a `TravelGate.Flag` naming a flag the build does not have.
- Throws `InvalidOperationException` once mods have finished loading and scripts or maps are already composed.
