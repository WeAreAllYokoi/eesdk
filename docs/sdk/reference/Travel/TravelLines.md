# TravelLines.cs

Source: `src/EmeraldExpansion.Sdk/Travel/TravelLines.cs`. Namespace: `EmeraldExpansion.Sdk.Travel`.

The dialogue a fast-travel Captain speaks at each step.

## `TravelLines`

```csharp
public sealed record TravelLines
```

What a fast-travel Captain says at each step of their script. Lines are wrapped to the two-line field message box at
run time by the game's `BreakStringAutomatic`, which scrolls a line at a time when a page runs past two lines; `\p`
starts a new page, and `\n` and `\l` become spaces (with runs of spaces collapsed to one). In any line, `{TICKET}` is
replaced with the display name given to [`FastTravel.AddTicket`](FastTravel.md#fasttraveladdticketstring-string-string)
(for any other item it is the item's constant without `ITEM_` with underscores as spaces, or an added item's content
name, so a Captain selling another item should write its name into `Sell` and `Bought`), and `{PRICE}` is replaced with
the price prefixed by the game's currency sign (`¥`). Each formatted line may encode to at most 900 bytes, leaving room
for placeholder expansion into `gStringVar4` (1000 bytes).

### `TravelLines.Default`

```csharp
public static TravelLines Default { get; }
```

The default Captain dialogue. The defaults are written for
[`TravelGate.Champion`](TravelGate.md#travelgatechampion); a Captain with other gates should replace `Locked` and
`Sell`.

Read-only.

### `TravelLines.Locked`

```csharp
public string Locked { get; init; }
```

Shown when none of this Captain's destinations is currently open.

Set when the object is created (`init`), read-only after that.

**Default:** `"Ahoy! My balloons fly to faraway lands!\pBut only a Pokémon League Champion may ride.\pCome back when you've proven yourself!"`.

### `TravelLines.Sell`

```csharp
public string Sell { get; init; }
```

Yes/no prompt offering to sell a ticket while the money box is shown.

Set when the object is created (`init`), read-only after that.

**Default:** `"Ahoy, Champion! A {TICKET} costs just {PRICE}. Would you like one?"`.

### `TravelLines.Bought`

```csharp
public string Bought { get; init; }
```

Shown right after charging the player and updating the money box, before the game's item-obtained message.

Set when the object is created (`init`), read-only after that.

**Default:** `"Here's your {TICKET}!"`.

### `TravelLines.Remind`

```csharp
public string Remind { get; init; }
```

Shown after the player receives the ticket.

Set when the object is created (`init`), read-only after that.

**Default:** `"Show it to me whenever you're ready to fly."`.

### `TravelLines.NoMoney`

```csharp
public string NoMoney { get; init; }
```

Shown when the player says yes to buying a ticket but does not have enough money.

Set when the object is created (`init`), read-only after that.

**Default:** `"Oh! You don't have enough money."`.

### `TravelLines.Declined`

```csharp
public string Declined { get; init; }
```

Shown when the player declines to buy a ticket.

Set when the object is created (`init`), read-only after that.

**Default:** `"Come back anytime!"`.

### `TravelLines.Board`

```csharp
public string Board { get; init; }
```

Prompt shown while the destination menu is open.

Set when the object is created (`init`), read-only after that.

**Default:** `"Ready to fly? Where would you like to go?"`.

### `TravelLines.Go`

```csharp
public string Go { get; init; }
```

Shown right after the player picks a destination and before departing.

Set when the object is created (`init`), read-only after that.

**Default:** `"Hold on tight! Up, up and away!"`.

### `TravelLines.Unavailable`

```csharp
public string Unavailable { get; init; }
```

Said when a trip to another server can't go ahead (that server is down, full or busy, or the save failed). The Captain
gives the ticket back with it.

Set when the object is created (`init`), read-only after that.

**Default:** `"Hmm… The winds aren't right for that trip. Let's try again a little later."`.
