using System.Text;
using System.Text.Json.Nodes;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class ComposedTableTests : IDisposable
{
    private const uint Table = 0x09E00000, Counts = Table + 0x100;

    public void Dispose()
    {
        Relocations.Reset();
        ContentRegistry.Reset();
        NativeMemory.Reset();
        Guest.Clear(Table, 0x200);
    }

    [Fact]
    public void ExplicitComposedViewReadsAddedRowsAndEffectiveCount()
    {
        Dispose();
        var descriptor = GameApiDescriptor.Parse(new MemoryStream(Encoding.UTF8.GetBytes("""
            {"format":"admg101-game-api-descriptor","formatVersion":1,
             "identity":{"gameId":"composed-table","modGameId":"synthetic","recipe":38,"romSha1":"0000000000000000000000000000000000000000","romSize":4,"elfSha256":"","compiler":"test","compilerFlags":""},
             "abi":"apcs-gnu","functions":{},"constants":{},
             "structs":{"Thing":{"size":4,"align":4,"fields":[{"name":"value","type":"u32","kind":"uint","offset":0,"size":4}]},
                        "ADMG_RegistryCounts":{"size":4,"align":4,"fields":[{"name":"things","type":"u32","kind":"uint","offset":0,"size":4}]}},
             "ids":{"things":{"source":"test","map":false,"names":{"THING_NONE":0,"THING_FIRST":1}}}}
            """)));
        Guest.U32(Table + 4, 19);
        Guest.U32(Counts, 3);
        Relocations.Register([("gThings", Table, 12)], [], (_, _) => { });
        var surface = new PlacedSurface(new Dictionary<string, uint> { ["gADMG_RegistryCounts"] = Counts });
        var kind = new ContentKind { Name = "things", CountField = "things", FirstAdded = 4, Table = "gThings", RowStruct = "Thing", Names = "things" };
        var registry = new ContentRegistry(descriptor, new GameSymbols(surface), [kind], _ => [], _ => { });
        registry.Install(null);
        SdkHost.Registry = registry;
        var ordinary = new DataTable<uint>("gThings", Table, 3, 4, null, (_, address) => Memory.Peek<uint>(address));
        Assert.Throws<InvalidOperationException>(() => ordinary.WithComposedContent());
        var added = registry.For("alpha").Add("things", "extra", row => row.Set("value", 70001));
        Relocations.Freeze();
        var composed = ordinary.WithComposedContent();
        uint addedId = registry.Report!.Added["things"][added];
        Assert.Equal(5, composed.Count);
        Assert.Equal(3, ordinary.Count);
        Assert.False(ordinary.Contains((int)addedId));
        Assert.NotEqual(Table, composed.Address);
        Assert.Equal(19u, composed[1]);
        Assert.Equal(70001u, composed[(int)addedId]);
        Assert.Throws<ArgumentOutOfRangeException>(() => composed[composed.Count]);
    }

    private static DataContext ListContext(string element, long marker)
    {
        var document = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "layouts", Target.GameId + ".json")))!;
        document["lists"]!["SpeciesInfo.teachableLearnset"] = new JsonObject
        {
            ["element"] = element,
            ["until"] = new JsonObject { ["value"] = marker },
        };
        var layout = SdkLayout.Parse(new MemoryStream(Encoding.UTF8.GetBytes(document.ToJsonString())));
        return new DataContext(SdkTestHost.Game(TestMods.C, layout, new PlacedSurface(new Dictionary<string, uint>()), false));
    }

    [Fact]
    public void APrimitiveListReaderUsesTheMeasuredFullWidthMarker()
    {
        uint pointer = Table + 0x150;
        Guest.U32(pointer, 70001);
        Guest.U32(pointer + 4, uint.MaxValue);
        Assert.Equal(new[] { pointer }, ListContext("u32", uint.MaxValue).TerminatedList("SpeciesInfo.teachableLearnset", pointer, 1));
    }

    [Fact]
    public void AStaleNarrowListSchemaIsRejectedBeforeScanning()
    {
        var context = ListContext("u16", uint.MaxValue);
        Assert.Contains("does not fit", Assert.Throws<InvalidDataException>(() => context.TerminatedList("SpeciesInfo.teachableLearnset", Table, 2)).Message);
    }

    [Fact]
    public void ASignedPrimitiveMarkerMatchesItsStoredBits()
    {
        uint pointer = Table + 0x150;
        Guest.S16(pointer, -12);
        Guest.S16(pointer + 2, -1);
        Assert.Equal(new[] { pointer }, ListContext("s16", -1).TerminatedList("SpeciesInfo.teachableLearnset", pointer, 1));
    }
}
