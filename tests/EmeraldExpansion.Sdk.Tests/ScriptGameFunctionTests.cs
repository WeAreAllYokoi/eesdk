using System.Text.Json;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The script builder's game-function commands against the build's own assembler: Fixtures/script-natives-fixture-r46.json
/// is tools/sdk-scripts/script-natives-fixture.s assembled by the build-46 tree's data pipeline (make_script_fixture.sh natives),
/// and the builder must write the same bytes for the same script. The fixture gives the game functions made-up addresses; the
/// test links with the same ones and numbers the specials from a specials table laid out in the order the build's
/// data/specials.inc numbers them (read back from the fixture), so the builder's special lookup runs as it does in the game.
/// Build 46's descriptor supplies the opcodes and names.
/// </summary>
public sealed class ScriptGameFunctionTests
{
    private const string GameId = Target.GameId;
    private const uint SpecialsTable = 0x08F00000, SpecialCode = 0x08800001;
    private static readonly Lazy<ScriptEncoding> R46 = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));
    private static readonly Lazy<Fixture> Natives = new(() => Fixture.Load("script-natives-fixture-r46.json"));

    // The addresses script-natives-fixture.s gives its callnative functions
    private static readonly Dictionary<string, uint> FixtureAddresses = new(StringComparer.Ordinal)
    {
        ["SetSpeaker"] = 0x09000001, ["ScrCmd_setvarword"] = 0x09000011, ["ScriptShowItemDescription"] = 0x09000021,
        ["ScriptHideItemDescription"] = 0x09000031, ["ScriptCreateFollowerNPC"] = 0x09000041, ["ScriptDestroyFollowerNPC"] = 0x09000051,
        ["ScriptFaceFollowerNPC"] = 0x09000061, ["ScriptHideNPCFollower"] = 0x09000071, ["HideNPCFollower"] = 0x09000081,
        ["ScriptCheckFollowerNPC"] = 0x09000091, ["ScriptUpdateFollowingMon"] = 0x090000A1, ["ScriptChangeFollowerNPCBattlePartner"] = 0x090000B1,
        ["ScriptSetFollowerNPC"] = 0x090000C1, ["ScrCmd_setstaticoutbreak"] = 0x090000D1, ["ScrCmd_setdynamicoutbreak"] = 0x090000E1,
        ["ScrCmd_editoutbreak"] = 0x090000F1, ["ScrCmd_checkhasactiveoutbreak"] = 0x09000101, ["ScrCmd_getmassoutbreakdata"] = 0x09000111,
    };

    private readonly ScriptEncoding _encoding = R46.Value;

    [Fact]
    public void BuildsTheSameBytesAsTheGamesAssembler()
    {
        var fixture = Natives.Value;
        Assert.Equal(GameId, fixture.GameId);
        var program = FixtureN();
        byte[] built = program.Link(fixture.Base, key => key == ContentKey.Parse("fixture-n:main") ? fixture.Base : throw new KeyNotFoundException(key.ToString()),
            functions: Functions(fixture));

        Assert.Equal(Convert.ToHexString(fixture.Bytes), Convert.ToHexString(built));
        Assert.Equal(["SetSpeaker", "ScrCmd_setvarword", "ScriptShowItemDescription", "ScriptHideItemDescription"], program.GameFunctions.Take(4));
        Assert.Contains("EnterCode", program.GameFunctions);
    }

    [Fact]
    public void WaitingSpecialsAndSpeakerNamesAreTheAssemblersOwn()
    {
        // The specials whose macro adds a waitstate, as the build's data/specials.inc sets them
        Assert.Equal(Natives.Value.WaitStateSpecials.Order(StringComparer.Ordinal), SpecialWaitStates.Names.Order(StringComparer.Ordinal));
        Assert.Contains("DoCableClubWarp", SpecialWaitStates.Names);
        Assert.DoesNotContain("EnterCode", SpecialWaitStates.Names);

        // setspeaker SP_NAME_PLAYER and SP_NAME_NONE are in the fixture; MOM sits between them in enum SpeakerNames
        Assert.Equal([0, 1, 2], Enum.GetValues<SpeakerName>().Select(n => (int)n));
    }

    [Fact]
    public void AnExplicitWaitStateAfterAnImplicitOneIsDroppedAsTheAssemblerDropsIt()
    {
        byte waitState = _encoding.Opcode("WAITSTATE");
        var functions = Functions(Natives.Value);
        byte[] Bytes(Func<ScriptBuilder, ScriptBuilder> build) => build(new ScriptBuilder(_encoding, "m")).Build().Link(0x02000000, _ => 0, functions: functions);

        Assert.Equal(1, Bytes(s => s.Special("DoCableClubWarp").WaitState()).Count(b => b == waitState));
        Assert.Equal(2, Bytes(s => s.Special("DoCableClubWarp").Nop().WaitState()).Count(b => b == waitState));
        Assert.Equal(1, Bytes(s => s.Special("EnterCode").WaitState()).Count(b => b == waitState));
        Assert.Equal(2, Bytes(s => s.WaitState().WaitState()).Length);
    }

    [Fact]
    public void FunctionsTheBuildLacksOrScriptsCannotCallAreRefused()
    {
        var s = new ScriptBuilder(_encoding, "m");
        Assert.Contains("has no function NoSuchFunction", Assert.Throws<NotSupportedException>(() => s.CallNative("NoSuchFunction")).Message);
        Assert.Contains("has no function NoSuchSpecial", Assert.Throws<NotSupportedException>(() => s.Special("NoSuchSpecial")).Message);
        Assert.Contains("script context", Assert.Throws<ArgumentException>(() => s.CallNative("GetStringWidth")).Message);  // (u8,ptr,s16)
        Assert.Contains("no parameters", Assert.Throws<ArgumentException>(() => s.Special("SetSpeaker")).Message);      // (ptr)
        Assert.Equal(0, s.Length); // nothing written for a refused command

        // Operands: widths, ids and text, refused rather than cut
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetSpeaker((SpeakerName)3));
        Assert.Throws<ArgumentException>(() => s.SetSpeaker("caf一"));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetVarWord("0x3FFF", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.HideFollowerNpc(256));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetStaticOutbreak(70_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.GetMassOutbreakData("VAR_RESULT", -1));
        Assert.Equal(0, s.Length);

        // A special that resolves to a function outside the specials table, or a function the running game lacks: refused at link
        var functions = Functions(Natives.Value);
        var notSpecial = new ScriptBuilder(_encoding, "m").Special("GetNameboxWindowId").End().Build();
        Assert.Contains("not in the build's specials table", Assert.Throws<KeyNotFoundException>(() => notSpecial.Link(0x02000000, _ => 0, functions: functions)).Message);
        var missing = new ScriptBuilder(_encoding, "m").CallNative("ScrCmd_gettimeofday").End().Build();
        Assert.Contains("no function ScrCmd_gettimeofday", Assert.Throws<KeyNotFoundException>(() => missing.Link(0x02000000, _ => 0, functions: functions)).Message);
        Assert.Contains("game functions", Assert.Throws<InvalidOperationException>(() => missing.Link(0x02000000, _ => 0)).Message);
    }

    // nameboxes/named-speaker-box: setspeaker's word is the speaker text placed after the code (an address in the script's own
    // native memory, which SetSpeaker accepts), shared with message text that is the same, or a gSpeakerNamesTable index
    [Fact]
    public void ANamedSpeakerScriptPointsTheSpeakerAtItsOwnText()
    {
        const uint At = 0x0E000000;
        var program = new ScriptBuilder(_encoding, "m").Lock().SetSpeaker("JEREMY").MsgBox("Yo!").SetSpeaker(SpeakerName.Player).MsgBox("JEREMY")
            .Release().End().Build();
        byte[] bytes = program.Link(At, _ => 0, functions: FixtureFunctions());
        byte callNative = _encoding.Opcode("CALLNATIVE");
        Assert.Equal(callNative, bytes[1]);
        Assert.Equal(0x09000001u, BitConverter.ToUInt32(bytes, 2));       // SetSpeaker, no requests_effects (as setspeaker writes it)
        uint name = BitConverter.ToUInt32(bytes, 6);
        Assert.Equal(At + (uint)program.CodeLength, name);                 // the first text after the code
        Assert.Equal(_encoding.EncodeText("JEREMY"), bytes[(int)(name - At)..(int)(name - At + 7)]);
        int player = Array.IndexOf(bytes, callNative, 10);
        Assert.Equal(2u, BitConverter.ToUInt32(bytes, player + 5));         // SP_NAME_PLAYER
        Assert.Equal(name, BitConverter.ToUInt32(bytes, player + 11));      // msgbox "JEREMY" reuses the speaker text
        Assert.Equal(program.CodeLength + 7 + 4, program.Length);           // "JEREMY" and "Yo!" once each
    }

    // item-descriptions/script-controlled-show-and-hide: the item goes to VAR_0x8006 (wide IDs through setvarword), then show,
    // the script's own commands, and hide, each with ROM_SIZE added as the requests_effects=1 macros write it
    [Fact]
    public void AnItemDescriptionScriptSetsTheItemAndShowsThenHides()
    {
        var added = ContentRef.Added(new ContentKey("m", "super-repel"));
        var program = new ScriptBuilder(_encoding, "m").Lock().SetVarWord("VAR_0x8006", added).ShowItemDescription().MsgBox("Look!")
            .HideItemDescription().Release().End().Build();
        byte[] bytes = program.Link(0x0E000000, _ => 0, _ => 70_000, FixtureFunctions());
        byte callNative = _encoding.Opcode("CALLNATIVE");
        // lock; callnative setvarword+ROM_SIZE, VAR_0x8006, 70000; callnative show+ROM_SIZE, 0; msgbox; callnative hide+ROM_SIZE
        Assert.Equal([callNative, 0x11, 0, 0, 0x0B, 0x06, 0x80, 0x70, 0x11, 0x01, 0x00], bytes[1..12]);
        Assert.Equal([callNative, 0x21, 0, 0, 0x0B, 0], bytes[12..18]);
        int hide = 18 + 6 + 2;  // loadword 0, text; callstd MSGBOX_DEFAULT
        Assert.Equal([callNative, 0x31, 0, 0, 0x0B, _encoding.Opcode("RELEASE"), _encoding.Opcode("END")], bytes[hide..(hide + 7)]);
    }

    [Fact]
    public void SetVarWordCarriesAddedItemsComposedIds()
    {
        var item = ContentRef.Added(new ContentKey("m", "super-repel"));
        var program = new ScriptBuilder(_encoding, "m").SetVarWord("VAR_0x8006", item).End().Build();
        Assert.Equal([item], program.Items);
        byte[] bytes = program.Link(0x02000000, _ => 0, i => i == item ? 70_000u : 0, Functions(Natives.Value));
        Assert.Equal(70_000u, BitConverter.ToUInt32(bytes, 7));                  // callnative word, var halfword, then the ID
        Assert.Equal(0x0B000011u, BitConverter.ToUInt32(bytes, 1));              // ScrCmd_setvarword + ROM_SIZE
        Assert.Throws<InvalidOperationException>(() => program.Link(0x02000000, _ => 0, _ => 0, Functions(Natives.Value)));  // ITEM_NONE
    }

    // maps/connections-doors-and-warps: warp map, warp, x, y with the map a 4-byte MapId (build 46), an added map's resolved at link
    [Fact]
    public void WarpsCarryAddedMapsComposedIds()
    {
        var cove = ContentRef.Added(new ContentKey("m", "cove"));
        var program = new ScriptBuilder(_encoding, "m").WarpSilent(cove, -1, 2, 3).Warp("MAP_ROUTE101", 1).End().Build();
        Assert.Equal([cove, ContentRef.Base("MAP_ROUTE101")], program.Maps);
        byte[] bytes = program.Link(0x02000000, _ => 0, null, null, m => m == cove ? 0x10002u : 0x1000u);
        byte wait = _encoding.Opcode("WAITSTATE");
        Assert.Equal([_encoding.Opcode("WARPSILENT"), 0x02, 0x00, 0x01, 0x00, 0xFF, 0x02, 0x00, 0x03, 0x00, wait], bytes[..11]);
        Assert.Equal([_encoding.Opcode("WARP"), 0x00, 0x10, 0x00, 0x00, 0x01, 0xFF, 0xFF, 0xFF, 0xFF, wait], bytes[11..22]);
        Assert.Equal(_encoding.Opcode("END"), bytes[22]);
        Assert.Throws<InvalidOperationException>(() => program.Link(0x02000000, _ => 0));  // no map resolver
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").Warp(cove, 300));
    }

    [Fact]
    public void ScriptsCallingFunctionsTheGameCannotGiveAreNotPlaced()
    {
        var log = new List<string>();
        (ContentKey, ScriptProgram)[] scripts =
        [
            (ContentKey.Parse("a:speaker"), new ScriptBuilder(_encoding, "a").SetSpeaker(SpeakerName.Player).End().Build()),
            (ContentKey.Parse("b:missing"), new ScriptBuilder(_encoding, "b").CallNative("ScrCmd_gettimeofday").End().Build()),
            (ContentKey.Parse("c:uses-b"), new ScriptBuilder(_encoding, "c").Call("b:missing").End().Build()),
        ];
        var placed = new ScriptRegistry(_encoding, log.Add, log.Add, Functions(Natives.Value)).Place(scripts, (_, _) => 0x0E000000, (_, _) => { });
        Assert.Equal([ContentKey.Parse("a:speaker")], placed.Placed.Keys);
        Assert.Contains("ScrCmd_gettimeofday", placed.Missing[ContentKey.Parse("b:missing")]);
        Assert.Contains("b:missing, which was not placed", placed.Missing[ContentKey.Parse("c:uses-b")]);

        var none = new ScriptRegistry(_encoding, log.Add, log.Add).Place(scripts[..1], (_, _) => 0x0E000000, (_, _) => { });
        Assert.Contains("resolves no game functions", none.Missing[ContentKey.Parse("a:speaker")]);
    }

    // tools/sdk-scripts/script-natives-fixture.s, command for command
    private ScriptProgram FixtureN()
    {
        var s = new ScriptBuilder(_encoding, "fixture-n");
        return s.SetSpeaker("JEREMY")
            .SetSpeaker(SpeakerName.Player)
            .SetSpeaker(SpeakerName.None)
            .SetVarWord("VAR_0x8006", 70000)
            .SetVarWord("VAR_RESULT", 0x12345678)
            .ShowItemDescription()
            .ShowBerryDescription()
            .HideItemDescription()
            .CallNative("ScriptFaceFollowerNPC")
            .CallNative("ScriptHideItemDescription", requestsEffects: true)
            .CallNative("ScriptCheckFollowerNPC", waitState: true)
            .WaitState()
            .Special("EnterCode")
            .WaitState()
            .Special("GetCodeFeedback")
            .SpecialVar("VAR_RESULT", "GetCodeFeedback")
            .Special("DoCableClubWarp")
            .WaitState()
            .CreateFollowerNpc(100, 0x1234, "main", 2)
            .CreateFollowerNpc(7, 1)
            .DestroyFollowerNpc()
            .FaceFollowerNpc()
            .HideFollowerNpc()
            .HideFollowerNpc(3)
            .CheckFollowerNpc()
            .UpdateFollowingMon()
            .ChangeFollowerBattler(3)
            .SetFollowerNpc(5, 2, "main", 1)
            .SetFollowerNpc(6, 2)
            .SetStaticOutbreak(2)
            .SetStaticOutbreak(3, noReplacement: false)
            .SetDynamicOutbreak(25, 10, 1, 2, 3, 4, 50, 7, 0x0102)
            .SetDynamicOutbreak(26, 11, 5, 6, 7, 8, 60, 9, 0x0203, noReplacement: false)
            .EditOutbreak()
            .EditOutbreak(species: 25, daysLeft: 3)
            .ClearActiveOutbreak()
            .StartOutbreak(1)
            .StartOutbreak(2, false, 27, 12)
            .StartOutbreak(species: 28, level: 13, map: 0x0304)
            .CheckHasActiveOutbreak()
            .GetMassOutbreakData("VAR_RESULT", 2)
            .End()
            .Build();
    }

    // The fixture's function addresses, and a specials table numbered as the build numbers it, each special at its own made-up
    // address (GetCodeFeedback's word with ROM_SIZE added, as a requests_effects=1 special's is)
    internal static ScriptGameFunctions FixtureFunctions() => Functions(Natives.Value);

    private static ScriptGameFunctions Functions(Fixture fixture)
    {
        var addresses = new Dictionary<string, uint>(FixtureAddresses, StringComparer.Ordinal);
        var memory = new Dictionary<uint, uint>();
        foreach (var (name, index) in fixture.Specials)
        {
            uint code = SpecialCode + 16 * (uint)index;
            addresses.TryAdd(name, code & ~1u);
            memory[SpecialsTable + 4 * (uint)index] = name == "GetCodeFeedback" ? code + ScriptGameFunctions.RomSize : code;
        }

        addresses["gSpecials"] = SpecialsTable;
        addresses["gSpecialsEnd"] = SpecialsTable + 4 * (uint)fixture.Specials.Count;
        addresses["GetNameboxWindowId"] = 0x08700000;  // a function, not a special
        return new ScriptGameFunctions(name => addresses.TryGetValue(name, out uint a) ? a : null, at => memory.GetValueOrDefault(at)); // a name listed twice leaves a gap
    }

    private sealed record Fixture(string GameId, uint Base, byte[] Bytes, IReadOnlyDictionary<string, int> Specials, IReadOnlyList<string> WaitStateSpecials)
    {
        public static Fixture Load(string name)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)));
            var root = json.RootElement;
            Assert.Equal("admg101-sdk-script-fixture", root.GetProperty("format").GetString());
            Assert.Equal("natives", root.GetProperty("kind").GetString());
            return new Fixture(
                root.GetProperty("gameId").GetString()!,
                root.GetProperty("base").GetUInt32(),
                Convert.FromHexString(root.GetProperty("bytes").GetString()!),
                root.GetProperty("specials").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32(), StringComparer.Ordinal),
                [.. root.GetProperty("waitstateSpecials").EnumerateArray().Select(e => e.GetString()!)]);
        }
    }
}
