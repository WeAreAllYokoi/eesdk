A mod can add fast-travel Captains to base maps: an NPC who checks which of their destinations are open, sells a ticket
if priced, opens a destination menu of every open destination, uses up the ticket on boarding, and warps the player to
the chosen destination. Fast travel is
[`game.FastTravel`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/FastTravel.md#fasttravel).

## Add a ticket and a Captain

Call [`AddTicket`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/FastTravel.md#fasttraveladdticketstring-string-string)
and [`AddCaptain`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/FastTravel.md#fasttraveladdcaptaintravelcaptain)
while your mod loads. This example puts a Captain in Lilycove City who sells a ticket and takes Champions to Vermilion
City:

```csharp
using ADMG101.ModApi;
using ADMG101.ModApi.Content;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Travel;

public sealed class BalloonMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);

        var ticket = game.FastTravel.AddTicket(
            "balloon-ticket",
            "BALLOON TICKET",
            "A ticket for a hot-air balloon ride.");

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
                    Opens = TravelGate.Champion,
                },
            ],
        });
    }
}
```

`AddTicket` copies `ITEM_SS_TICKET` (Key Items pocket, icon, no field use) and sets your display name and description.
Leave `Price` at `0` for free travel that needs no ticket.

## Multiple destinations

A [`TravelCaptain`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelCaptain.md#travelcaptain)
takes 1 to 8 [`TravelDestination`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelDestination.md#traveldestination)
entries. Each destination has its own `MenuName` (at most 16 characters), `LandsAt` spot and `Opens` gate. When the
player boards, the menu lists every currently open destination followed by `CANCEL`; if none are open, the Captain says
`Lines.Locked`.

## Gates and dialogue

[`TravelGate`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelGate.md#travelgate)
decides whether a destination is open when the player talks to the Captain: `Champion` (default, Hoenn or Kanto),
`Badges(count)` (1–8 badges in Hoenn or in Kanto), `Flag(name)`, `When(call => ...)`, `Always`, or `Never`.

[`TravelLines`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelLines.md#travellines)
holds the Captain's dialogue. Lines are wrapped to the two-line field message box at run time by the game's
`BreakStringAutomatic`, which scrolls a line at a time when a page runs past two lines; `\p` starts a new page, and
`\n` and `\l` become spaces. Start from `TravelLines.Default` with a `with` expression to change individual lines; the
defaults are written for `TravelGate.Champion`, so a Captain with other gates should replace `Locked` and `Sell`.
`{TICKET}` is replaced with the display name given to `AddTicket` (for any other item it falls back to the item's
constant without `ITEM_` with underscores as spaces, or an added item's content name, so a Captain selling another item
should write its name into `Sell` and `Bought`), and `{PRICE}` is replaced with the price and currency sign (`¥`).

## Destinations on another server

On a cluster that puts Hoenn and Kanto on different game servers, give a destination its server's id:

```csharp
new TravelDestination
{
    Name = "vermilion",
    MenuName = "VERMILION CITY",
    LandsAt = new TravelSpot(ContentRef.Base("MAP_VERMILION_CITY"), 22, 18),
    Server = "kanto-1",
}
```

After the take-off the picture stays white while the game saves and the server hands the character over; the other
server plays the arrival. If the trip can't go ahead (that server is down, full or busy), the player comes back down
beside the Captain, who says
[`TravelLines.Unavailable`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelLines.md#travellinesunavailable)
and gives the ticket back. In single player the same destination is an ordinary warp.

## Journeys

By default, picking a destination runs a plain warp to `LandsAt`. Set
[`TravelCaptain.Journey`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelCaptain.md#travelcaptainjourney)
(or override per destination with
[`TravelDestination.Journey`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/TravelDestination.md#traveldestinationjourney))
to replace the plain warp with an animated take-off and arrival.

The SDK includes
[`BalloonJourney`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/BalloonJourney.md#balloonjourney),
a hot air balloon trip that parks a balloon beside the Captain (showing the strip's first frame, standing still; it
sways gently only in the air), hops the player into the basket, lifts off with a 75% camera zoom-out and 4-sided cloud
cover into a white fade, and plays the reverse descent and hop-out on arrival (facing the destination Captain if one
stands next to `LandsAt`, otherwise facing down).

Your mod ships its own balloon art PNGs inside its built package (a horizontal strip of `FrameCount` 64×96 frames, at
most 16 colours for 4bpp OAM sprites) and a front mask for each: a 64×96 PNG laid over the first frame whose
non-transparent pixels mark the basket's front and rim, the parts drawn in front of the rider (rows 64 to 95 only). The
rider sits at the same height in every balloon; `RiderOffsetX` moves them left or right to centre them on a basket that
isn't centred in its frame. The mod registers each PNG in `mod.Resources` and passes a
[`BalloonArt`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/BalloonJourney.md#balloonart)
(or a `Func<BalloonArt>` selector to pick a random balloon for each Captain's map; the player arrives in the one they boarded):

```csharp
using ADMG101.ModApi;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Resources;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Travel;

public sealed class BalloonMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);

        // Register balloon strips and their front masks bundled inside the built mod package
        BalloonArt[] designs =
        [
            RegisterBalloon(mod, "balloon-1", frameCount: 17, riderOffsetX: -1),
            RegisterBalloon(mod, "balloon-2", frameCount: 17, riderOffsetX: 0),
        ];

        var journey = new BalloonJourney(
            () => designs[Random.Shared.Next(designs.Length)],
            basketOffsetTilesX: 2,
            basketOffsetTilesY: 0);

        var ticket = game.FastTravel.AddTicket(
            "balloon-ticket",
            "BALLOON TICKET",
            "A ticket for a hot-air balloon ride.");

        game.FastTravel.AddCaptain(new TravelCaptain
        {
            Name = "lilycove",
            Spot = new TravelSpot(ContentRef.Base("MAP_LILYCOVE_CITY"), 20, 12),
            Price = 1,
            Ticket = ticket,
            Journey = journey,
            Destinations =
            [
                new TravelDestination
                {
                    Name = "vermilion",
                    MenuName = "VERMILION CITY",
                    LandsAt = new TravelSpot(ContentRef.Base("MAP_VERMILION_CITY"), 22, 18),
                    Opens = TravelGate.Champion,
                },
            ],
        });
    }

    private static BalloonArt RegisterBalloon(Mod mod, string name, int frameCount, int riderOffsetX)
    {
        var key = ModKey.Of(mod.Manifest.Id, name);
        var front = ModKey.Of(mod.Manifest.Id, name + "-front");
        mod.Resources.Add(mod, key, GbaFormats.Png, () => mod.ReadFile($"assets/{name}.png"));
        mod.Resources.Add(mod, front, GbaFormats.Png, () => mod.ReadFile($"assets/{name}-front.png"));
        return new BalloonArt(key, front, FrameCount: frameCount, RiderOffsetX: riderOffsetX);
    }
}
```

`BalloonArt.CloudEdge` defaults to the SDK's built-in 64×24 cloud-edge strip (`BalloonArt.DefaultCloudEdge`), or you can
pass your own `ModKey` for a custom cover edge. You can also implement
[`ITravelJourney`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Travel/ITravelJourney.md#itraveljourney)
directly for other vehicles or transitions.
