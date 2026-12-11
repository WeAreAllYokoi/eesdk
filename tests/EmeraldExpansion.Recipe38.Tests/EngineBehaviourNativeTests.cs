using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // object-palettes/dynamic-overworld-palettes: Expansion's dynamic overworld palettes are always compiled in (no config option).
    // In the field (gReservedSpritePaletteCount 0 after FreeAllSpritePalettes, as ResumeMap leaves it) an object's palette takes any
    // free slot by its tag, objects with the same tag share that slot, and a freed slot goes to the next tag.
    private static object VerifyDynamicOverworldPalettes(ExpansionGame game, GuestContext context)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        const uint None = 0xFF;

        Call("FreeAllSpritePalettes");
        Assert.Equal(0u, (uint)Memory.Read8(game.Symbols.Address("gReservedSpritePaletteCount")));
        uint brendan = Named("OBJ_EVENT_PAL_TAG_BRENDAN"), may = Named("OBJ_EVENT_PAL_TAG_MAY");
        uint a = Call("LoadObjectEventPalette", brendan), b = Call("LoadObjectEventPalette", may);
        Assert.NotEqual(None, a);
        Assert.NotEqual(None, b);
        Assert.NotEqual(a, b);
        Assert.Equal(a, Call("LoadObjectEventPalette", brendan));      // the same tag shares its slot
        Assert.Equal(brendan, Call("GetSpritePaletteTagByPaletteNum", a));

        // Distinct tags fill the remaining slots in turn; with all 16 taken (and no field to free generated encounters) a new tag gets none
        string[] names = ["NPC_1", "NPC_2", "NPC_3", "NPC_4", "NPC_1_REFLECTION", "NPC_2_REFLECTION", "NPC_3_REFLECTION", "NPC_4_REFLECTION",
            "QUINTY_PLUMP", "TRUCK", "VIGOROTH", "ZIGZAGOON", "MOVING_BOX", "CABLE_CAR", "SSTIDAL", "KYOGRE", "GROUDON", "POOCHYENA"];
        var slots = new Dictionary<string, uint> { ["BRENDAN"] = a, ["MAY"] = b };
        uint refused = 0;
        string? firstRefused = null;
        foreach (string name in names)
        {
            uint slot = Call("LoadObjectEventPalette", Named("OBJ_EVENT_PAL_TAG_" + name));
            if (slot == None) { refused++; firstRefused ??= name; continue; }
            Assert.DoesNotContain(slot, slots.Values);
            slots[name] = slot;
        }
        Assert.Equal(16, slots.Count);
        Assert.True(refused > 0, "a tag beyond the 16 slots is refused");

        // A freed slot goes to the next tag that needs one
        Call("FreeSpritePaletteByTag", may);
        Assert.Equal(None, Call("IndexOfSpritePaletteTag", may));
        uint reused = Call("LoadObjectEventPalette", Named("OBJ_EVENT_PAL_TAG_" + firstRefused));
        Assert.Equal(b, reused);
        Call("FreeAllSpritePalettes");
        return new { slots = slots.OrderBy(p => p.Value).Select(p => $"{p.Key}:{p.Value}"), refusedWhenFull = refused, freedSlotReused = new { tag = firstRefused, slot = reused } };
    }

    // battle-pacing/simultaneous-hp-bar-changes: always on in 1.17.1 (no option). A move that damages several battlers updates
    // their HP bars together: CancelerHealthBarUpdate emits every damaged battler's health bar update in one pass and marks all
    // their controllers, so the bars drain at once instead of one after another. A double wild battle in which the player's lead
    // uses Icy Wind (both foes) shows both foes' updates issued on the same frame with both controllers running.
    private static object VerifySimultaneousHpBars(ExpansionGame game, GuestContext context)
    {
        var h = new FrameHarness(game, context);
        h.AfterCallbacks = () => h.Call("MapMusicMain");
        try
        {
            h.StartPrivateGame();
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_ICY_WIND");
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_ICY_WIND");
            h.Warp("MAP_ROUTE101", 10, 10);
            uint exec = h.Address("gBattleControllerExecFlags");
            var updates = new List<(long Frame, uint Battler, uint Side, uint ExecFlags)>();
            game.Functions.Wrap("BtlController_EmitHealthBarUpdate", (c, next) =>
            {
                uint battler = c.Argument(0);
                next();
                updates.Add((h.Frames, battler, Memory.Read8(h.Address("gBattlerPositions") + battler) & 1u, Memory.Read32(exec)));   // B_SIDE_OPPONENT = 1
            });
            uint blissey = (uint)game.Ids.Species["SPECIES_BLISSEY"];
            h.Call("CreateScriptedDoubleWildMon", blissey, 40, 0, blissey, 40, 0);
            h.Call("BattleSetup_StartScriptedDoubleWildBattle");

            // A on alternate frames chooses FIGHT and each Mewtwo's first move (Icy Wind needs no target)
            IGrouping<long, (long Frame, uint Battler, uint Side, uint ExecFlags)>? together = null;
            uint flags = 0;
            for (int i = 0; i < 8000 && together is null; i++)
            {
                h.Frame(i % 2 == 0 ? FrameHarness.A : (ushort)0);
                together = updates.Where(u => u.Side == 1).GroupBy(u => u.Frame).FirstOrDefault(g => g.Select(u => u.Battler).Distinct().Count() >= 2);
                flags = Memory.Read32(exec);   // the frame's end: the controllers marked after the updates, draining
            }

            Assert.True(together is not null, $"no frame updated both foes' HP bars ({updates.Count} updates: {string.Join(", ", updates.Select(u => $"f{u.Frame}:b{u.Battler}"))})");
            var foes = together!.Select(u => u.Battler).Distinct().Order().ToArray();
            foreach (uint battler in foes) Assert.NotEqual(0u, flags & (1u << (int)battler));   // both controllers run the drain at once
            return new { frame = together!.Key, foes, execFlags = $"0x{flags:X}", updatesBefore = updates.Count(u => u.Frame < together!.Key) };
        }
        finally { h.FreeAll(); }
    }
}
