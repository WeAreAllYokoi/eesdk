using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using LibRecomp.Mods;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;
using ModKey = ADMG101.ModApi.ModKey;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string BehaviourProvidersFeature = "behaviour-providers";

    // What the claimed providers saw, in the order the game's dispatch points called them
    private sealed class BehaviourProbe
    {
        public List<string> Calls { get; } = [];
        public List<(string Mode, uint Species, uint EvolutionItem, uint ModeArgument)> Queries { get; } = [];
    }

    private sealed class TypeModifier(Func<uint, uint> change) : IBattleModifier
    {
        public uint ModifyTypeEffectiveness(DamageQuery query, uint multiplier) => change(multiplier);
    }

    private sealed class Method(Func<EvolutionQuery, bool> matches) : IEvolutionMethod
    {
        public bool Matches(EvolutionQuery query) => matches(query);
    }

    // The host's order (NativeHostProgram): the content registry and the behaviour dispatch install with the game's functions, mods
    // declare rows and claim behaviours while they load, and the dispatch points are hooked as the relocations freeze.
    private static BehaviourProbe PrepareBehaviourProviders(ExpansionGame first, ExpansionGame second, GameAssemblyBinding binding, string work)
    {
        var layout = first.Layout;
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "behaviour-providers-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, layout.Descriptor.Identity.GameId, layout.Descriptor.Identity.RomSha1, layout.Descriptor, owner => owner != "platform:native-section");
        new ContentRegistry(layout.Descriptor, new GameSymbols(binding), ExpansionContent.Kinds(layout.Descriptor), ScriptEncoding.For(layout).EncodeText, _ => { }).InstallForSdk(save.Store);
        BehaviourDispatch.Install(layout.Descriptor, SdkTestHost.View(binding), Console.WriteLine, Console.WriteLine);

        var probe = new BehaviourProbe();
        // Item 440's two names: the claim of the mod higher in the list (the first) must win whichever name each mod used
        GameBehaviours.Modifier(first.Mod, BehaviourTarget.Item(ContentRef.Base("ITEM_BLACKGLASSES")), new TypeModifier(m => { probe.Calls.Add("glasses priority 10"); return m + 1; }));
        GameBehaviours.Modifier(second.Mod, BehaviourTarget.Item(ContentRef.Base("ITEM_BLACK_GLASSES")), new TypeModifier(m => { probe.Calls.Add("glasses priority 0"); return m + 2; }));
        // An ability both battlers will have: once per calculation
        GameBehaviours.Modifier(first.Mod, BehaviourTarget.Ability(ContentRef.Base("ABILITY_SAND_VEIL")), new TypeModifier(m => { probe.Calls.Add("sand veil"); return m * 2; }));

        // Zigzagoon's only evolution row asks a method that records what each check passes and never evolves; Poochyena's evolves at
        // the end of a battle (EVO_MODE_BATTLE_SPECIAL) after 3 critical hits in it (IF_CRITICAL_HITS_GE, which reads the party index).
        // That method also matches a trade (EVO_MODE_TRADE), where the row's conditions get the trade partner
        ushort record = GameBehaviours.EvolutionMethod(first.Mod, ModKey.Parse("native-proof-a:evolution/mode-probe"), new Method(q =>
        {
            probe.Queries.Add((q.Mode, q.Species, q.EvolutionItem, q.ModeArgument));
            return false;
        }));
        ushort battleEnd = GameBehaviours.EvolutionMethod(first.Mod, ModKey.Parse("native-proof-a:evolution/battle-end"), new Method(q => q.Mode is "EVO_MODE_BATTLE_SPECIAL" or "EVO_MODE_TRADE"));
        Assert.True(layout.Descriptor.TryGetNamedValue("IF_CRITICAL_HITS_GE", out long criticalHits));
        first.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_ZIGZAGOON"), r => r
            .SetList("evolutions", [e => e.Set("method", record).Set("param", 0).Set("targetSpecies", "SPECIES_LINOONE")]));
        first.Content.Patch(ExpansionContent.Species, ContentRef.Base("SPECIES_POOCHYENA"), r => r
            .SetList("evolutions", [e => e.Set("method", battleEnd).Set("param", 0).Set("targetSpecies", "SPECIES_MIGHTYENA")
                .SetList("params", [c => c.Set("condition", criticalHits).Set("arg1", 3)])]));
        return probe;
    }

    // Behaviour providers through the game's own dispatch points on build 46: a type effectiveness calculation by the game's
    // CalcTypeEffectivenessMultiplier, the after-battle evolution checks by the game's TryEvolvePokemon, and the battle-end check with
    // a critical-hit condition by GetEvolutionTargetSpecies, called with what TryEvolvePokemon passes.
    private static void VerifyBehaviourProviders(ExpansionGame game, GuestContext context, BehaviourProbe probe, string work)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint Address(string name) => game.Symbols.Address(name);
        var layout = game.Layout;
        void Write(FieldAccess field, uint structAddress, uint value)
        {
            uint at = field.AddressIn(structAddress);
            if (field.Field!.IsBitField)
            {
                uint original = field.Field.Size switch { 1 => Memory.Read8(at), 2 => Memory.Read16(at), _ => Memory.Read32(at) };
                uint mask = ((1u << field.Field.BitCount) - 1) << field.Field.BitShift;
                value = (original & ~mask) | ((value << field.Field.BitShift) & mask);
            }
            switch (field.Field.Size)
            {
                case 1: Memory.Write8(at, (byte)value); break;
                case 2: Memory.Write16(at, (ushort)value); break;
                default: Memory.Write32(at, value); break;
            }
        }
        uint heap = NativeMemory.Allocate(0x40000, "behaviour-proof-heap");
        Call("InitHeap", heap, 0x40000);
        uint save1 = NativeMemory.Allocate(layout.Struct("SaveBlock1").Size, "behaviour-proof-save1");
        uint save2 = NativeMemory.Allocate(layout.Struct("SaveBlock2").Size, "behaviour-proof-save2");
        Memory.Write32(Address("gSaveBlock1Ptr"), save1); Memory.Write32(Address("gSaveBlock2Ptr"), save2);
        uint playerName = save2 + (uint)layout.Struct("SaveBlock2")["playerName"].Offset;
        Memory.Write8(playerName, 0xBB); Memory.Write8(playerName + 1, 0xFF);
        int monBytes = layout.Struct("Pokemon").Size;
        uint PartyMon(int slot) => game.Party.Address + (uint)(slot * monBytes);

        // EE_R38_BEHAVIOUR_PARTS (alias, shared-ability, evolution-modes, conditions, trade-partner; default all) runs the parts
        // one at a time, so each can be shown to fail on its own against older SDK code
        string[] parts = (Environment.GetEnvironmentVariable("EE_R38_BEHAVIOUR_PARTS") is { Length: > 0 } list ? list : "alias,shared-ability,evolution-modes,conditions,trade-partner").Split(',');
        uint unmodified = 0, alias = 0, shared = 0, withTwo = 0, withThree = 0;
        List<string> aliasCalls = [], sharedCalls = [];
        uint criticalHits = Address("gPartyCriticalHits");

        if (parts.Contains("alias") || parts.Contains("shared-ability"))
        {
            // Modifiers, through the game's CalcTypeEffectivenessMultiplier: Zigzagoon's Tackle against Zigzagoon is neutral (4096)
            var battleField = layout.Access("Main", "inBattle");
            uint battleByte = battleField.AddressIn(Address("gMain"));
            byte battleMask = (byte)(1 << battleField.Field!.BitShift);
            Memory.Write32(Address("gBattleTypeFlags"), 0);
            Call("AllocateBattleResources");
            try
            {
                Memory.Write8(battleByte, (byte)(Memory.Read8(battleByte) | battleMask));
                Memory.Write8(Address("gBattlersCount"), 2); Memory.Write8(Address("gAbsentBattlerFlags"), 0);
                Memory.Write8(Address("gBattlerPositions"), (byte)Id("B_POSITION_PLAYER_LEFT"));
                Memory.Write8(Address("gBattlerPositions") + 1, (byte)Id("B_POSITION_OPPONENT_LEFT"));
                Memory.Write32(Address("gBattlerPartyIndexes"), 0);
                uint BattleMon(uint index) => Address("gBattleMons") + index * (uint)layout.Struct("BattlePokemon").Size;
                foreach (uint index in new uint[] { 0, 1 })
                {
                    uint mon = Call("GetBattlerMon", index);
                    Call("CreateMonWithIVsPersonality", mon, Id("SPECIES_ZIGZAGOON"), 5, 0, 0);
                    Call("PokemonToBattleMon", mon, BattleMon(index));
                }
                uint ctx = NativeMemory.Allocate(layout.Struct("DamageContext").Size, "behaviour-proof-damage-context");
                Write(layout.Access("DamageContext", "battlerAtk"), ctx, 0);
                Write(layout.Access("DamageContext", "battlerDef"), ctx, 1);
                foreach (string field in new[] { "move", "chosenMove", "baseMove" }) Write(layout.Access("DamageContext", field), ctx, Id("MOVE_TACKLE"));
                Write(layout.Access("DamageContext", "moveType"), ctx, Id("TYPE_NORMAL"));
                // No claimed content takes part: the game's own multiplier, untouched
                unmodified = Call("CalcTypeEffectivenessMultiplier", ctx);
                Assert.Empty(probe.Calls);
                uint Effectiveness(uint ability, uint item, List<string> calls)
                {
                    Write(layout.Access("BattlePokemon", "ability"), BattleMon(0), ability);
                    Write(layout.Access("BattlePokemon", "ability"), BattleMon(1), ability);
                    Write(layout.Access("BattlePokemon", "item"), BattleMon(0), item);
                    probe.Calls.Clear();
                    uint result = Call("CalcTypeEffectivenessMultiplier", ctx);
                    calls.AddRange(probe.Calls);
                    return result;
                }
                // The attacker holds item 440, claimed by two mods under its two names
                if (parts.Contains("alias")) alias = Effectiveness(0, Id("ITEM_BLACKGLASSES"), aliasCalls);
                // Both battlers have Sand Veil, claimed once
                if (parts.Contains("shared-ability")) shared = Effectiveness(Id("ABILITY_SAND_VEIL"), 0, sharedCalls);
            }
            finally
            {
                Call("FreeBattleResources");
                Memory.Write8(battleByte, (byte)(Memory.Read8(battleByte) & ~battleMask));
            }
            Assert.Equal(4096u, unmodified);
            // The claim of the mod higher in the list wins whichever name each mod used (+1)
            if (parts.Contains("alias"))
            {
                Assert.Equal(["glasses priority 10"], aliasCalls);
                Assert.Equal(4096u + 1, alias);
            }
            // The defender's Sand Veil is the same claim as the attacker's, and runs once (x2, not x4)
            if (parts.Contains("shared-ability"))
            {
                Assert.Equal(["sand veil"], sharedCalls);
                Assert.Equal(4096u * 2, shared);
            }
        }

        if (parts.Contains("evolution-modes"))
        {
            // After a battle: Zigzagoon in slots 0 and 1, slot 2 empty; slots 1 and 2 levelled up (slot 2's bit shows in slot 1's mask)
            for (int slot = 0; slot < 6; slot++) Call("ZeroMonData", PartyMon(slot));
            Call("CreateMonWithIVsPersonality", PartyMon(0), Id("SPECIES_ZIGZAGOON"), 5, 0, 0);
            Call("CreateMonWithIVsPersonality", PartyMon(1), Id("SPECIES_ZIGZAGOON"), 5, 0, 0);
            Memory.Write8(game.Party.CountAddress, 2);
            for (uint slot = 0; slot < 6; slot++) Memory.Write8(criticalHits + slot, 0);
            Memory.Write8(Address("gTriedEvolving"), 0);
            Memory.Write8(Address("gLeveledUpInBattle"), 0b0110);
            Memory.Write32(Address("gBattleTypeFlags"), 0);
            Call("TryEvolvePokemon");
            Assert.Equal(Address("ReturnFromBattleToOverworld") & ~1u, Memory.Read32(Address("gBattleMainFunc")) & ~1u); // nothing evolved
            uint zigzagoon = Id("SPECIES_ZIGZAGOON");
            // EVO_MODE_BATTLE_SPECIAL passes each party index; EVO_MODE_BATTLE_ONLY passes gLeveledUpInBattle with that slot's bit cleared
            Assert.Equal([("EVO_MODE_BATTLE_SPECIAL", zigzagoon, 0u, 0u), ("EVO_MODE_BATTLE_SPECIAL", zigzagoon, 0u, 1u),
                ("EVO_MODE_BATTLE_ONLY", zigzagoon, 0u, 0b0100u)], probe.Queries);
        }

        if (parts.Contains("conditions") || parts.Contains("trade-partner"))
        {
            // What the game's DoesMonMeetAdditionalConditions receives from the dispatch, compared with what the caller of
            // GetEvolutionTargetSpecies passed. A wrong trade partner is not passed on: the game would assert on its held item and
            // stop in its crash screen, so the call is answered "not met" and the comparison below fails instead.
            var seen = new List<(uint Mon, uint Partner, uint PartyId, uint CanStop, uint State)>();
            uint expectedPartner = 0;
            game.Functions.Wrap("DoesMonMeetAdditionalConditions", (c, next) =>
            {
                uint partner = c.Argument(2);
                seen.Add((c.Argument(0), partner, c.Argument(3), c.Argument(4), c.Argument(5)));
                if (partner == expectedPartner) next();
                else c.Result = 0;
            });
            Call("CreateMonWithIVsPersonality", PartyMon(0), Id("SPECIES_ZIGZAGOON"), 5, 0, 0);
            Call("CreateMonWithIVsPersonality", PartyMon(2), Id("SPECIES_POOCHYENA"), 5, 0, 0);
            Memory.Write8(game.Party.CountAddress, 3);
            uint canStop = NativeMemory.Allocate(4, "behaviour-proof-can-stop");
            uint check = Id("CHECK_EVO");
            if (parts.Contains("conditions"))
            {
                // The battle-end row's IF_CRITICAL_HITS_GE 3 counts slot 2's critical hits, as TryEvolvePokemon's call passes slot 2
                uint BattleEnd() => Call("GetEvolutionTargetSpecies", PartyMon(2), Id("EVO_MODE_BATTLE_SPECIAL"), 2, 0, canStop, check);
                Memory.Write8(criticalHits + 2, 2);
                withTwo = BattleEnd();
                Memory.Write8(criticalHits + 2, 3);
                withThree = BattleEnd();
                Assert.Equal((0u, Id("SPECIES_MIGHTYENA")), (withTwo, withThree));
                Assert.Equal([(PartyMon(2), 0u, 2u, canStop, check), (PartyMon(2), 0u, 2u, canStop, check)], seen);
            }
            if (parts.Contains("trade-partner"))
            {
                // A trade check with slot 0 as the partner (a pointer no register holds by chance): the row's conditions get
                // exactly that partner, PARTY_SIZE as the party index (outside EVO_MODE_BATTLE_SPECIAL), and the same stop flag and state
                seen.Clear();
                expectedPartner = PartyMon(0);
                uint traded = Call("GetEvolutionTargetSpecies", PartyMon(2), Id("EVO_MODE_TRADE"), 0, PartyMon(0), canStop, check);
                Assert.Equal([(PartyMon(2), PartyMon(0), Id("PARTY_SIZE"), canStop, check)], seen);
                Assert.Equal(0u, traded); // IF_CRITICAL_HITS_GE is never met without a party index
            }
        }
        Memory.Write32(Address("gBattleMainFunc"), 0);

        File.WriteAllText(Path.Combine(work, "worker-output", "behaviour-providers-native.json"), System.Text.Json.JsonSerializer.Serialize(new
        {
            status = "PASS", parts, unmodified, alias, aliasCalls, shared, sharedCalls,
            queries = probe.Queries.Select(q => new { q.Mode, q.Species, q.EvolutionItem, q.ModeArgument }), withTwo, withThree,
        }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}
