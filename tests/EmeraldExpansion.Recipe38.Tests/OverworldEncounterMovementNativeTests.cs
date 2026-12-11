using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // include/constants/event_object_movement.h:88-93, :185-186
    private const byte MovementWanderOwe = 0x53, MovementChaseOwe = 0x54, MovementFleeOwe = 0x55, MovementWatchOwe = 0x56, MovementApproachOwe = 0x57, MovementDespawnOwe = 0x58;
    private const uint FieldEffectExclamationMark = 0, FieldEffectQuestionMark = 33; // include/constants/field_effects.h:4,37 (the emote actions start these)

    private sealed record OweMovementCase(string Name, byte Movement, int X, int Y);

    // owe/wander-chase-and-flee and owe/watch-approach-or-disappear: each movement type on a declared overworld encounter (Zigzagoon,
    // ManualEncounterTemplate.MovementType) on Route 101's open ground, the player standing south of it at (8, 12). Real frames: the
    // object's own sprite callback runs the movement (Route 101's grass and Birch's scene objects are out of the way). One object
    // is shown per case through its hiding flag; the others stay hidden. Every behaviour row in this build has a 4-tile view cone,
    // 3 wide, so an object 3 tiles north facing south (the initial facing, event_object_movement.c:498-503) sees the player.
    private static object VerifyOweMovements(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, bool chaseFamily)
    {
        OweMovementCase[] cases = chaseFamily
            ? [new("wander", MovementWanderOwe, 5, 9), new("flee", MovementFleeOwe, 8, 9), new("chase", MovementChaseOwe, 8, 9)]
            : [new("watch", MovementWatchOwe, 8, 9), new("approach", MovementApproachOwe, 8, 8), new("disappear", MovementDespawnOwe, 8, 9)];
        InstallPrivateRegistry(game, binding, output, "owe-movement");
        var route101 = game.Ids.Maps["MAP_ROUTE101"];
        uint zigzagoon = (uint)game.Ids.Species["SPECIES_ZIGZAGOON"];
        var descriptor = game.Layout.Descriptor;
        ushort HidingFlag(int i) => checked((ushort)(descriptor.TryGetNamedValue($"FLAG_UNUSED_0x02{i}", out long v) ? v : throw new InvalidDataException("no unused flag")));
        for (int i = 0; i < cases.Length; i++)
            game.OverworldEncounters.DeclareManual(route101, new((byte)(200 + i), zigzagoon, 5, new(cases[i].X, cases[i].Y))
            {
                MovementType = cases[i].Movement, MovementRangeX = 3, MovementRangeY = 3, Elevation = 3, HidingFlag = HidingFlag(i),
            });
        if (chaseFamily) game.Config.ConfigureNamed("WE_OWE_FLEE_DESPAWN", "TRUE");
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        var owe = new OweView(game, context, h);
        var battles = new List<uint>();
        game.Functions.Wrap("CB2_InitBattle", (c, next) => { battles.Add(h.CallIn(((LibRecomp.Guest.GuestContext)c), "GetMonData2", h.EnemyMon(0), h.Named("MON_DATA_SPECIES"))); next(); });
        int exclamations = 0, questions = 0;
        game.Functions.Wrap("FieldEffectStart", (c, next) =>
        {
            uint effect = c.Argument(0);
            if (effect == FieldEffectExclamationMark) exclamations++;
            if (effect == FieldEffectQuestionMark) questions++;
            next();
        });
        var results = new List<object>();
        try
        {
            h.StartPrivateGame();
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_PSYCHIC");
            uint offset = h.Named("MAP_OFFSET");
            for (int i = 0; i < cases.Length; i++)
            {
                var c = cases[i];
                for (int j = 0; j < cases.Length; j++) { if (j == i) h.Call("FlagClear", HidingFlag(j)); else h.Call("FlagSet", HidingFlag(j)); }
                h.Warp("MAP_ROUTE101", 8, 12);
                uint slot = h.Call("GetObjectEventIdByLocalId", (uint)(200 + i));
                Assert.True(slot < h.Named("OBJECT_EVENTS_COUNT"), c.Name + ": the declared encounter did not load");
                Assert.Equal((uint)c.Movement, owe.Read(slot, "movementType"));
                uint player = owe.Player;
                int Distance() => Math.Abs(owe.X(slot) - owe.X(player)) + Math.Abs(owe.Y(slot) - owe.Y(player));
                bool Active() => owe.Read(slot, "active") != 0 && owe.Read(slot, "localId") == (uint)(200 + i);
                int start = Distance(), minimum = start, maximum = start, moved = 0, lastX = owe.X(slot), lastY = owe.Y(slot);
                var actions = new SortedSet<uint>();
                int battlesBefore = battles.Count, frames = 0, goneAt = -1, exclamationsBefore = exclamations, questionsBefore = questions;
                int limit = c.Name == "chase" ? 900 : 600;
                for (; frames < limit; frames++)
                {
                    h.Frame();
                    if (battles.Count > battlesBefore) break; // the chase reached the player and started its battle
                    if (!Active()) { goneAt = frames; break; }
                    actions.Add(owe.Read(slot, "movementActionId"));
                    int d = Distance();
                    minimum = Math.Min(minimum, d); maximum = Math.Max(maximum, d);
                    if (owe.X(slot) != lastX || owe.Y(slot) != lastY) { moved++; lastX = owe.X(slot); lastY = owe.Y(slot); }
                }
                if (c.Name == "chase" && battles.Count == battlesBefore) // contact removes the object as its battle starts, before CB2_InitBattle
                    for (int wait = 0; wait < 600 && battles.Count == battlesBefore; wait++) h.Frame();
                bool exclaimed = exclamations > exclamationsBefore, asked = questions > questionsBefore, noticed = exclaimed || asked;
                var result = new { c.Name, start, minimum, maximum, moved, frames, goneAt, battle = battles.Count > battlesBefore,
                    exclamation = exclaimed, question = asked, actions = actions.ToArray(), final = goneAt < 0 && battles.Count == battlesBefore ? Distance() : -1 };
                results.Add(result);
                string why = $"{c.Name}: {System.Text.Json.JsonSerializer.Serialize(result)}";
                switch (c.Name)
                {
                    case "wander": // never notices the player (CanAwareOWESeePlayer is FALSE for wander), walks about
                        Assert.False(noticed, why); Assert.True(moved > 0, why); Assert.Equal(-1, goneAt); Assert.False(result.battle, why);
                        break;
                    case "flee": // notices, then runs: farther away than it started, or gone once cornered (WE_OWE_FLEE_DESPAWN)
                        Assert.True(result.exclamation, why); Assert.False(result.battle, why);
                        Assert.True(maximum > start || goneAt >= 0, why);
                        break;
                    case "chase": // notices, closes in, and its contact starts the wild battle
                        Assert.True(result.exclamation, why); Assert.True(minimum < start, why); Assert.True(result.battle, why);
                        Assert.Equal(zigzagoon, battles[^1]);
                        h.PlayUntilIdle("the chase battle", 40_000);
                        break;
                    case "watch": // notices with a question mark and keeps its tile
                        Assert.True(result.question, why); Assert.Equal(0, moved); Assert.Equal(-1, goneAt); Assert.False(result.battle, why);
                        break;
                    case "approach": // comes closer and keeps OWE_APPROACH_DISTANCE (2) without touching the player
                        Assert.True(noticed, why); Assert.True(minimum < start, why); Assert.False(result.battle, why); Assert.Equal(-1, goneAt);
                        Assert.InRange(result.final, 1, 3);
                        break;
                    case "disappear": // notices with an exclamation mark, then removes itself (OWE_DESPAWN_FRAMES)
                        Assert.True(result.exclamation, why); Assert.True(goneAt >= 0, why); Assert.False(result.battle, why);
                        break;
                }
            }
            return new { cases = results, frames = h.Frames, boundary = "Declared (manual) encounters with an explicit movement type; generated encounters use the same movement callbacks via their species' behaviour row" };
        }
        finally { h.FreeAll(); }
    }
}
