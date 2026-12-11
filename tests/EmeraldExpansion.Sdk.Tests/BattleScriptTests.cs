using System.Text.Json;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The battle script builder and the move effect registry over build 46: Fixtures/battle-script-fixture-r46.json is
/// tools/sdk-scripts/battle-script-fixture.s assembled by build 46's own pipeline (make_script_fixture.sh battle), and the
/// builder must write the same bytes; build 46 has the move effect kind, and its two-turn behaviour follows the effect flags
/// (ADMG_TWO_TURN_EFFECT_FLAGS), so added two-turn effects are taken and a semi-invulnerable one must also be two-turn.
/// </summary>
public sealed class BattleScriptTests
{
    private const string GameId = Target.GameId;
    private static readonly BattleScriptNative FixtureNative = new("fixture", "native", 0x90000021);
    private static readonly Dictionary<string, uint> GameScripts = new()
    {
        ["BattleScript_MoveEnd"] = 0x0828D505, ["BattleScript_MoveResolution"] = 0x0828D4FB,
    };

    private static readonly Lazy<SdkLayout> R46 = new(() => SdkLayout.From(ApiDescriptors.Load(GameId)));

    private readonly SdkLayout _layout = R46.Value;

    [Fact]
    public void BuildsTheSameBytesAsTheGamesAssembler()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "battle-script-fixture-r46.json")));
        var root = json.RootElement;
        Assert.Equal("battle", root.GetProperty("kind").GetString());
        Assert.Equal(GameId, root.GetProperty("gameId").GetString());
        uint address = root.GetProperty("scripts").GetProperty("battle:effect").GetUInt32();

        var s = new BattleScriptBuilder(_layout);
        ScriptLabel sub = s.Label("sub"), end = s.Label("end");
        var program = s.AttackCanceler()
            .WaitMessage(64)
            .CallNative(FixtureNative)
            .AttackAnimation()
            .WaitAnimation()
            .Pause(32)
            .PrintString(300)
            .PlaySe(21)
            .Call(sub)
            .Call("BattleScript_MoveResolution")
            .Goto(end)
            .End()
            .Mark(sub)
            .Return()
            .Mark(end)
            .GotoMoveEnd()
            .Build();

        Assert.Equal(root.GetProperty("bytes").GetString()!.ToUpperInvariant(), Convert.ToHexString(program.Link(address, name => GameScripts[name])));
        Assert.Equal(["BattleScript_MoveEnd", "BattleScript_MoveResolution"], program.References.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void RefusesWhatItCannotEncode()
    {
        var s = new BattleScriptBuilder(_layout);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.WaitMessage(70_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Pause(-1));
        Assert.Throws<NotSupportedException>(() => s.Opcode("NO_SUCH_COMMAND"));
        var dangling = new BattleScriptBuilder(_layout);
        dangling.Goto(dangling.Label("nowhere"));
        Assert.Contains("nowhere", Assert.Throws<InvalidOperationException>(() => dangling.Build()).Message);
        Assert.Throws<ArgumentException>(() => new BattleScriptBuilder(_layout).Goto(new BattleScriptBuilder(_layout).DefineLabel()));
    }

    [Fact]
    public void JumpsToTheGameGoOnlyToCartridgeLabelsThatAreNotCFunctions()
    {
        var symbols = new GameSymbols(new PlacedSurface(new Dictionary<string, uint>
        {
            ["BattleScript_MoveEnd"] = 0x0828D505, ["gBattleMons"] = 0x02024084,
            // A build that moves its battle scripts into the extended ROM
            ["BattleScript_Moved"] = 0x40012345,
        }));
        Assert.Equal(0x40012345u, GameBattleScripts.ScriptAddress(symbols, "BattleScript_Moved"));
        // Every one of these resolves to an address, which is all a jump target needed before
        Assert.True(symbols.TryGetAddress("Probe", out _));
        Assert.True(symbols.TryGetAddress("gBattleMons", out _));

        Assert.Equal(0x0828D505u, GameBattleScripts.ScriptAddress(symbols, "BattleScript_MoveEnd"));
        Assert.Contains("C function Probe", Assert.Throws<ArgumentException>(() => GameBattleScripts.ScriptAddress(symbols, "Probe")).Message);
        Assert.Contains("outside the cartridge", Assert.Throws<ArgumentException>(() => GameBattleScripts.ScriptAddress(symbols, "gBattleMons")).Message);
        Assert.Throws<KeyNotFoundException>(() => GameBattleScripts.ScriptAddress(symbols, "BattleScript_NoSuchScript"));
    }

    [Fact]
    public void Build46HasTheMoveEffectRegistry()
    {
        var descriptor = _layout.Descriptor;
        Assert.True(ExpansionContent.IsRegistryCapable(descriptor));
        var kind = Assert.Single(ExpansionContent.Kinds(descriptor), k => k.Name == ExpansionContent.MoveEffects);
        Assert.Equal((uint)descriptor.Constant("FIRST_ADDED_MOVE_EFFECT"), kind.FirstAdded);
        Assert.Equal(_layout.Ids.Tables["moveEffects"].Count + 1, (int)kind.FirstAdded);  // NUM_BATTLE_MOVE_EFFECTS + 1
        Assert.Equal("gBattleMoveEffects", kind.Table);
        Assert.Equal("moveEffects", kind.CountField);
        Assert.Contains(descriptor.Struct("ADMG_RegistryCounts").Fields, f => f.Name == "moveEffects");
    }

    [Fact]
    public void AddedTwoTurnMoveEffectsMustChargeToBeSemiInvulnerable()
    {
        Assert.True(_layout.Descriptor.Constants.ContainsKey("ADMG_TWO_TURN_EFFECT_FLAGS"));
        var kind = ExpansionContent.Kinds(_layout.Descriptor).Single(k => k.Name == ExpansionContent.MoveEffects);
        var layout = _layout.Descriptor.Struct("BattleMoveEffect");
        byte[] plain = new byte[layout.Size];

        Assert.Null(kind.ValidateRow!(layout, plain, null));
        byte[] twoTurn = WithFlag(layout, plain, "twoTurnEffect");
        Assert.Null(kind.ValidateRow(layout, twoTurn, null));
        Assert.Null(kind.ValidateRow(layout, twoTurn, plain));                // a change that sets it
        Assert.Null(kind.ValidateRow(layout, WithFlag(layout, twoTurn, "semiInvulnerableEffect"), null));

        byte[] semiOnly = WithFlag(layout, plain, "semiInvulnerableEffect");
        Assert.Contains("without twoTurnEffect", kind.ValidateRow(layout, semiOnly, null));
        Assert.Contains("without twoTurnEffect", kind.ValidateRow(layout, semiOnly, plain));

        byte[] protect = WithFlag(layout, plain, "usesProtectCounter");
        Assert.Null(kind.ValidateRow(layout, protect, null));
    }

    private static byte[] WithFlag(StructLayout layout, byte[] row, string name)
    {
        var field = layout[name];
        byte[] copy = (byte[])row.Clone();
        int bit = field.IsBitField ? field.BitShift : 0;
        copy[field.Offset + (bit / 8)] |= (byte)(1 << (bit % 8));
        return copy;
    }
}
