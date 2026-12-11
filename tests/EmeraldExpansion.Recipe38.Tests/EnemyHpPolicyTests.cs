using System.Text.Json;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using ADMG101.Modding.Binding;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyEnemyHpPolicy(ExpansionGame game, ExpansionGame other, GameAssemblyBinding binding, GuestContext context)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "enemy-hp-proof-" + name);
        uint heap = NativeMemory.Allocate(0x40000, "enemy-hp-proof-heap");
        Call("InitHeap", heap, 0x40000);
        Call("SetDefaultFontsPointer");
        uint battle = Allocate("BattleStruct");
        Memory.Write32(game.Symbols.Address("gBattleStruct"), battle);
        // Toggle-back uses the native healthbar records and bar font, not only the visible sprite records.
        Call("AllocateBattleSpritesData");
        Call("AllocateMonSpritesGfx");
        uint spriteData = Memory.Read32(game.Symbols.Address("gBattleSpritesDataPtr"));
        Assert.NotEqual(0u, spriteData);
        uint battlers = Memory.Read32(spriteData + (uint)game.Layout.Struct("BattleSpriteData")["battlerData"].Offset);
        Assert.NotEqual(0u, battlers);
        Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), Allocate("SaveBlock1"));
        Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), Allocate("SaveBlock2"));
        uint positions = game.Symbols.Address("gBattlerPositions"), counts = game.Symbols.Address("gPartiesCount");
        Memory.Write8(positions, (byte)Id("B_POSITION_PLAYER_LEFT"));
        Memory.Write8(positions + 1, (byte)Id("B_POSITION_OPPONENT_LEFT"));
        Memory.Write8(positions + 2, (byte)Id("B_POSITION_PLAYER_RIGHT"));
        Memory.Write8(positions + 3, (byte)Id("B_POSITION_OPPONENT_RIGHT"));
        uint coordinates = NativeMemory.Allocate(4, "enemy-hp-proof-coordinates");
        uint loaded = 0;
        game.Functions.Wrap("LoadCompressedSpriteSheet", (call, next) =>
        {
            loaded = Memory.Read32(call.Argument(0) + (uint)game.Layout.Struct("CompressedSpriteSheet")["data"].Offset);
            next(); // Keep the real decompression and sprite allocation path.
        });
        var printed = new List<byte[]>();
        game.Functions.Wrap("AddSpriteTextPrinterParameterized6", (call, next) =>
        {
            // Capture the native formatted text at the rendering boundary; no visual scene is started.
            uint text = call.Argument(8);
            var bytes = new List<byte>();
            for (int i = 0; i < 16; i++)
            {
                byte value = Memory.Read8(text + (uint)i);
                if (value == 0xFF) break; // EOS, pinned Expansion character ABI.
                bytes.Add(value);
            }
            printed.Add(bytes.ToArray());
        });
        var cases = new List<object>();
        Assert.False((game.Config.Default(context, "B_HP_PERCENTAGE_DISPLAY") != 0));
        foreach (bool enabled in new[] { false, true, false })
        {
            game.Config.Configure("B_HP_PERCENTAGE_DISPLAY", (enabled) ? 1u : 0u);
            Assert.Equal(enabled, (other.Config.Current(context, "B_HP_PERCENTAGE_DISPLAY") != 0));
            Assert.False((game.Config.Current(context, "I_FISHING_CHAIN") != 0));
            Memory.Write32(game.Symbols.Address("gBattleTypeFlags"), 0);
            Memory.Write8(counts, 1); Memory.Write8(counts + 1, 1);
            Call("ResetSpriteData");
            Call("FreeAllSpritePalettes");
            Call("BattleLoadAllHealthBoxesGfx", 1);
            Call("BattleLoadAllHealthBoxesGfx", 3);
            uint expectedSheet = game.Symbols.Address(enabled ? "gHealthboxSinglesOpponentLargeGfx" : "gHealthboxSinglesOpponentGfx");
            Assert.Equal(expectedSheet, loaded);
            Call("BattleLoadAllHealthBoxesGfx", 4);
            Call("BattleLoadAllHealthBoxesGfx", 5);
            Call("GetBattlerHealthboxCoords", 1, coordinates, coordinates + 2);
            int x = unchecked((short)Memory.Read16(coordinates)), y = unchecked((short)Memory.Read16(coordinates + 2));
            Assert.Equal(44, x); Assert.Equal(enabled ? 22 : 30, y);
            Call("GetBattlerHealthboxCoords", 0, coordinates, coordinates + 2);
            Assert.Equal(158u, Memory.Read16(coordinates)); Assert.Equal(88u, Memory.Read16(coordinates + 2));
            uint box = Call("CreateBattlerHealthboxSprites", 1);
            Assert.True(box < 64);
            uint sprite = game.Symbols.Address("gSprites") + box * (uint)game.Layout.Struct("Sprite").Size;
            uint oam = sprite + (uint)game.Layout.Struct("Sprite")["oam"].Offset;
            Assert.Equal(enabled ? 0u : 1u, game.Layout.Access("OamData", "shape").ReadUInt(oam));
            foreach (uint hp in new uint[] { 0, 1, 50, 100 })
            {
                printed.Clear();
                Call("UpdateHpTextInHealthbox", box, 0, hp, 100);
                Assert.Equal(enabled ? 1 : 0, printed.Count);
                if (enabled)
                {
                    // Pinned Expansion character ABI: digits start at CHAR_0 (0xA1), percent is 0x5B.
                    uint percent = hp == 0 ? 0 : Math.Max(hp, 1);
                    byte[] expected = percent.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        .Select(c => (byte)(0xA1 + c - '0')).Append((byte)0x5B).ToArray();
                    Assert.Equal(expected, printed.Single().Where(value => value != 0 && value != 0x77).ToArray());
                }
                cases.Add(new { enabled, layout = "single-opponent", hp, maxHp = 100, textCalls = printed.Count, x, y, selectedSheet = expectedSheet });
            }
            Memory.Write32(game.Symbols.Address("gBattleTypeFlags"), Id("BATTLE_TYPE_DOUBLE"));
            Memory.Write8(counts, 2); Memory.Write8(counts + 1, 2);
            Call("GetBattlerHealthboxCoords", 1, coordinates, coordinates + 2);
            Assert.Equal(44u, Memory.Read16(coordinates)); Assert.Equal(19u, Memory.Read16(coordinates + 2));

            // Normal two-on-two battle: allocate the real native sheets, sprites and party records.
            Call("ResetSpriteData");
            Call("FreeAllSpritePalettes");
            for (uint state = 1; state <= 9; state++) Call("BattleLoadAllHealthBoxesGfx", state);
            Memory.Write8(game.Symbols.Address("gBattlersCount"), 4);
            uint healthboxes = game.Symbols.Address("gHealthboxSpriteIds");
            uint partyIndexes = game.Symbols.Address("gBattlerPartyIndexes");
            int battlerStride = game.Layout.Struct("BattleSpriteInfo").Size;
            var hpTextFlag = game.Layout.Access("BattleSpriteInfo", "hpNumbersNoBars");
            uint[] currentHp = [75, 50, 120, 25];
            uint[] maximumHp = [150, 100, 200, 100];
            for (uint battler = 0; battler < 4; battler++)
            {
                Memory.Write8(partyIndexes + battler, (byte)(battler / 2));
                uint mon = Call("GetBattlerMon", battler);
                Call("CreateRandomMon", mon, (uint)game.Ids.Species["SPECIES_PIKACHU"], 50);
                Memory.Write16(mon + (uint)game.Layout.Struct("Pokemon")["hp"].Offset, (ushort)currentHp[battler]);
                Memory.Write16(mon + (uint)game.Layout.Struct("Pokemon")["maxHP"].Offset, (ushort)maximumHp[battler]);
                uint healthbox = Call("CreateBattlerHealthboxSprites", battler);
                Assert.True(healthbox < 64);
                Memory.Write8(healthboxes + battler, (byte)healthbox);
                Assert.False(hpTextFlag.ReadBool(battlers + battler * (uint)battlerStride));
            }
            printed.Clear();
            Call("SwapHpBarsWithHpText");
            for (uint battler = 0; battler < 4; battler++)
                Assert.Equal((battler & 1) == 0 || enabled, hpTextFlag.ReadBool(battlers + battler * (uint)battlerStride));
            var percentages = printed.Where(text => text.Contains((byte)0x5B)).Select(text => text.Where(value => value != 0 && value != 0x77).ToArray()).ToArray();
            Assert.Equal(enabled ? 2 : 0, percentages.Length);
            if (enabled)
            {
                Assert.Contains(percentages, text => text.SequenceEqual(new byte[] { 0xA6, 0xA1, 0x5B })); // 50%
                Assert.Contains(percentages, text => text.SequenceEqual(new byte[] { 0xA3, 0xA6, 0x5B })); // 25%
            }
            cases.Add(new { enabled, layout = "doubles", transition = "bars-to-text", opponentPercentageCalls = percentages.Length });
            printed.Clear();
            Call("SwapHpBarsWithHpText");
            for (uint battler = 0; battler < 4; battler++)
                Assert.False(hpTextFlag.ReadBool(battlers + battler * (uint)battlerStride));
            Assert.DoesNotContain(printed, text => text.Contains((byte)0x5B));
            cases.Add(new { enabled, layout = "doubles", transition = "text-to-bars", opponentPercentageCalls = 0 });
        }
        string? report = Environment.GetEnvironmentVariable("EE_R38_ENEMY_HP_REPORT");
        if (!string.IsNullOrWhiteSpace(report))
        {
            Assert.False(File.Exists(report));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);
            File.WriteAllText(report, JsonSerializer.Serialize(new { featureKey = "enemy-hp/percentage-display", cases }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
