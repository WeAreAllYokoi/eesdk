using AGBModern;
using LibRecomp;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // item-descriptions: OW_SHOW_ITEM_DESCRIPTIONS on the game's own found-item script (Std_FindItem -> EventScript_PickUpItem,
    // showitemdescription / hideitemdescription in data/scripts/obtain_item.inc; overworld.c ScriptShowItemDescription,
    // ScriptHideItemDescription, ShowItemIconSprite), with the host item-seen store for the first-time mode.
    // item-descriptions variants: "always", "first-time" and "off", the three OW_SHOW_ITEM_DESCRIPTIONS modes
    private static void ConfigureItemDescriptions(GameConfig config, string variant) => config.ConfigureNamed("OW_SHOW_ITEM_DESCRIPTIONS", variant switch
    {
        "always" => "OW_ITEM_DESCRIPTIONS_ALWAYS", "first-time" => "OW_ITEM_DESCRIPTIONS_FIRST_TIME", "off" => "OW_ITEM_DESCRIPTIONS_OFF",
        _ => throw new ArgumentException("item-descriptions variant " + variant),
    });

    private static void VerifyItemDescriptions(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        const uint itemTag = 0x2722 | 0x8000; // ITEM_TAG, 0x2722 | BLEND_IMMUNE_FLAG (overworld.c)
        var sprite = game.Layout.Struct("Sprite");
        uint sprites = scene.Address("gSprites"), maxSprites = scene.Named("MAX_SPRITES");
        uint iconIdAt = scene.Address("sItemIconSpriteId");
        int windowsAdded = 0, windowsRemoved = 0;
        game.Functions.Wrap("AddWindow", (_, next) => { windowsAdded++; next(); });
        game.Functions.Wrap("RemoveWindow", (_, next) => { windowsRemoved++; next(); });
        // What each show drew: a header window, the icon sprite and its position, OBJ-window copy under Flash
        var shows = new List<(int Windows, uint IconId, bool TagLoaded, short X2, short Y2, bool CopyToObjWin, uint Dispcnt)>();
        var hides = new List<(int WindowsRemoved, bool TagLoaded)>();
        bool TagLoaded(GuestContext c) => game.Functions.Call(c, "IndexOfSpriteTileTag", itemTag).Value != 0xFF;
        game.Functions.Wrap("ScriptShowItemDescription", (c, next) =>
        {
            int before = windowsAdded;
            next();
            uint id = Memory.Read8(iconIdAt);
            uint at = sprites + id * (uint)sprite.Size;
            bool drawn = id < maxSprites && TagLoaded(((LibRecomp.Guest.GuestContext)c));
            shows.Add((windowsAdded - before, id, drawn, drawn ? (short)Memory.Read16(at + (uint)sprite["x2"].Offset) : (short)0, drawn ? (short)Memory.Read16(at + (uint)sprite["y2"].Offset) : (short)0,
                drawn && sprite.Access("copyToObjWin").ReadUInt(at) != 0, game.Functions.Call(c, "GetGpuReg", 0).Value));
        });
        game.Functions.Wrap("ScriptHideItemDescription", (c, next) => { int before = windowsRemoved; next(); hides.Add((windowsRemoved - before, TagLoaded(((LibRecomp.Guest.GuestContext)c)))); });

        scene.Warp("MAP_ROUTE101", 10, 10);
        uint findItem = scene.Address("Std_FindItem");
        // The found-item standard script as finditem's callstd runs it: VAR_0x8000 item, VAR_0x8001 count; call Std_FindItem, end
        void PickUp(string item)
        {
            uint id = scene.Item(item), before = scene.Call("CountTotalItemQuantityInBag", id);
            Memory.Write16(scene.Address("gSpecialVar_0x8000"), (ushort)id);
            Memory.Write16(scene.Address("gSpecialVar_0x8001"), 1);
            Memory.Write16(scene.Address("gSpecialVar_LastTalked"), 0);
            scene.RunScript(scene.NewScript().Op("CALL").Word(findItem).Op("END"), "find-" + item);
            scene.PlayUntilIdle("finding " + item, 6000);
            Assert.Equal(before + 1, scene.Call("CountTotalItemQuantityInBag", id));
        }
        uint Seen(string item) => scene.Call("GetSetItemObtained", scene.Item(item), scene.Named("FLAG_GET_ITEM_OBTAINED"));

        switch (variant)
        {
            case "always":
            {
                // show-every-pickup-description: ALWAYS draws the header box and the icon in it on every pickup; hide removes both
                Assert.Equal(1u, scene.Call("ADMG_ItemDescriptionsEnabled"));
                PickUp("ITEM_POTION");
                PickUp("ITEM_POTION");
                Assert.Equal(2, shows.Count);
                Assert.Equal(2, hides.Count);
                foreach (var (show, hide) in shows.Zip(hides))
                {
                    Assert.True(show.Windows == 1 && show.TagLoaded && show.X2 == 26 && show.Y2 == 24, $"ALWAYS show: {show}");
                    Assert.True(hide.WindowsRemoved == 1 && !hide.TagLoaded, $"ALWAYS hide: {hide}");
                }
                Assert.Equal(0u, Seen("ITEM_POTION")); // ALWAYS keeps no seen state
                cases.Add(new { feature = "item-descriptions/show-every-pickup-description", mode = "OW_ITEM_DESCRIPTIONS_ALWAYS", item = "ITEM_POTION", pickups = 2,
                    headerWindowsPerPickup = shows.Select(s => s.Windows), iconAt = shows.Select(s => new[] { s.X2, s.Y2 }), windowsRemovedPerPickup = hides.Select(h => h.WindowsRemoved) });

                uint FlashAt() => scene.SaveBlock1 + scene.Offset("SaveBlock1", "flashLevel"); // the save blocks move
                Memory.Write8(FlashAt(), 1);
                const uint objWindowOn = 0x8000; // DISPCNT_OBJWIN_ON
                PickUp("ITEM_POTION");
                Memory.Write8(FlashAt(), 0);
                var flash = shows[^1];
                Assert.True(flash.TagLoaded && flash.CopyToObjWin && (flash.Dispcnt & objWindowOn) != 0, $"Flash show: {flash}");
                bool objWindowAfterHide = (scene.Call("GetGpuReg", 0) & objWindowOn) != 0;
                // Fill every free sprite slot, then pick an item up
                uint dummy = scene.Address("gDummySpriteTemplate");
                var fillers = new List<uint>();
                for (uint id; (id = scene.Call("CreateSpriteUnchecked", dummy, 0, 0, 0)) < maxSprites;) fillers.Add(id); // CreateSprite fatal-asserts when full
                uint spare = sprites + maxSprites * (uint)sprite.Size;
                byte[] spareBefore = new byte[sprite.Size];
                for (int i = 0; i < spareBefore.Length; i++) spareBefore[i] = Memory.Read8(spare + (uint)i);
                PickUp("ITEM_POTION");
                var full = shows[^1];
                bool spareUnchanged = Enumerable.Range(0, sprite.Size).All(i => Memory.Read8(spare + (uint)i) == spareBefore[i]);
                foreach (uint id in fillers) scene.Call("DestroySprite", sprites + id * (uint)sprite.Size);
                Assert.Equal(maxSprites, full.IconId);
                Assert.True(spareUnchanged, "gSprites[MAX_SPRITES] changed when the description was hidden");
                cases.Add(new { feature = "item-descriptions/pickup-item-icon", mode = "OW_ITEM_DESCRIPTIONS_ALWAYS", flashLevel1 = new { copyToObjWin = flash.CopyToObjWin, dispcntObjWindowOn = true, objWindowStillOnAfterHide = objWindowAfterHide },
                    fullSpriteTable = new { fillerSprites = fillers.Count, iconSpriteId = full.IconId, headerWindows = full.Windows, spareDummyUnchanged = spareUnchanged },
                    surveyNote = "gSprites is declared [MAX_SPRITES + 1] (sprite.c), so DestroyItemIconSprite on a failed icon touches the inactive dummy entry, not memory past the table" });
                break;
            }
            case "first-time":
            {
                // show-a-description-only-the-first-time: the header the first time; afterwards only the icon, in the message box
                Assert.Equal(1u, scene.Call("ADMG_ItemDescriptionsEnabled")); // the host item-seen store is attached
                Assert.Equal(0u, Seen("ITEM_ANTIDOTE"));
                PickUp("ITEM_ANTIDOTE");
                Assert.Equal(1u, Seen("ITEM_ANTIDOTE"));
                PickUp("ITEM_ANTIDOTE");
                Assert.True(shows[0].Windows == 1 && shows[0].TagLoaded && shows[0].X2 == 26 && shows[0].Y2 == 24, $"first-time show: {shows[0]}");
                Assert.True(hides[0].WindowsRemoved == 1 && !hides[0].TagLoaded, $"first-time hide: {hides[0]}");
                Assert.True(shows[1].Windows == 0 && shows[1].TagLoaded && shows[1].X2 == 213 && shows[1].Y2 == 140, $"seen show: {shows[1]}");
                Assert.True(hides[1].WindowsRemoved == 0 && !hides[1].TagLoaded, $"seen hide: {hides[1]}");
                Assert.Equal(0u, Seen("ITEM_PARALYZE_HEAL"));
                cases.Add(new { feature = "item-descriptions/show-a-description-only-the-first-time", mode = "OW_ITEM_DESCRIPTIONS_FIRST_TIME", item = "ITEM_ANTIDOTE",
                    first = new { headerWindows = shows[0].Windows, iconAt = new[] { shows[0].X2, shows[0].Y2 }, windowsRemoved = hides[0].WindowsRemoved },
                    second = new { headerWindows = shows[1].Windows, iconAt = new[] { shows[1].X2, shows[1].Y2 }, windowsRemoved = hides[1].WindowsRemoved },
                    seenAfterFirstPickup = true, otherItemsUnseen = true });

                break;
            }
            case "off":
            {
                // pickup-item-icon: the icon follows the description: none when OFF; on the OBJ window under Flash; a full sprite table
                // makes AddItemIconSprite return MAX_SPRITES, and hide then destroys gSprites[MAX_SPRITES], the table's spare dummy entry
                Assert.Equal(0u, scene.Call("ADMG_ItemDescriptionsEnabled"));
                PickUp("ITEM_POTION");
                Assert.True(shows.Count == 1 && shows[0].Windows == 0 && !shows[0].TagLoaded && hides[0].WindowsRemoved == 0, $"OFF: {shows[0]} {hides[0]}");
                cases.Add(new { feature = "item-descriptions/pickup-item-icon", mode = "OW_ITEM_DESCRIPTIONS_OFF", showRan = shows.Count, icon = shows[0].TagLoaded, headerWindows = shows[0].Windows });
                break;
            }
        }
    }
}
