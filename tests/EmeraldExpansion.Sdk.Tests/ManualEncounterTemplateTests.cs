using System.Text.Json.Nodes;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed partial class ManualOverworldEncounterTests
{
    private static SdkLayout TemplateLayout(string fixture) => Layout(fixture, edit: root =>
    {
        root["functions"]!["ADMG_ComposeMapObjectHeader"] = TestDescriptors.Prototype("(u32,ptr)->ptr");
        foreach (var (key, value) in new[] { ("OBJECT_EVENT_TEMPLATES_COUNT", 64), ("LOCALID_CAMERA", 127),
            ("LOCALID_BERRY_BLENDER_PLAYER_END", 240), ("MAX_RFU_PLAYERS", 5), ("OBJ_KIND_NORMAL", 0),
            ("OBJ_EVENT_MON", 16384), ("OBJ_EVENT_MON_SHINY", 8192), ("OBJ_EVENT_MON_FEMALE", 4096),
            ("OBJ_EVENT_MON_SPECIES_MASK", 4095), ("TRAINER_TYPE_OW_WILD_ENCOUNTER", 9), ("MAX_LEVEL", 100) })
            root["constants"]![key] = value;
        JsonObject Field(string name, string type, string kind, int offset, int size) => new()
        { ["name"] = name, ["type"] = type, ["kind"] = kind, ["offset"] = offset, ["size"] = size };
        JsonObject Struct(int size, params JsonObject[] fields) => new()
        { ["size"] = size, ["align"] = 4, ["fields"] = new JsonArray(fields.Select(f => (JsonNode)f).ToArray()) };
        // Deliberately different offsets from native source structs.
        root["structs"]!["MapHeader"] = Struct(16, Field("events", "const struct MapEvents *", "pointer", 8, 4));
        root["structs"]!["MapEvents"] = Struct(16, Field("objectEventCount", "u8", "uint", 3, 1),
            Field("objectEvents", "const struct ObjectEventTemplate *", "pointer", 12, 4));
        root["structs"]!["ObjectEventTemplate"] = Struct(40,
            Field("localId", "u8", "uint", 2, 1), Field("graphicsId", "u16", "uint", 4, 2),
            Field("kind", "u8", "uint", 6, 1), Field("x", "s16", "int", 8, 2), Field("y", "s16", "int", 10, 2),
            Field("elevation", "u8", "uint", 12, 1), Field("movementType", "u8", "uint", 13, 1),
            Field("movementRangeX", "u16", "uint", 14, 2), Field("movementRangeY", "u16", "uint", 16, 2),
            Field("trainerType", "u16", "uint", 18, 2), Field("trainerRange_berryTreeId", "u16", "uint", 20, 2),
            Field("script", "const u8 *", "pointer", 24, 4), Field("flagId", "u16", "uint", 28, 2));
    });

    [Fact]
    public void OwnedDeclarationsComposeThroughOneNativeMapHeaderAndPreserveOriginalTemplates()
    {
        Relocations.Reset();
        var native = Native("recipe38-map-template-compose");
        var layout = TemplateLayout("recipe38-map-template-compose");
        ExpansionGame? attachedFirst = null, attachedSecond = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attachedFirst = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false),
            mod => attachedSecond = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        Assert.True(ModSession.IsLoaded(session[1]));
        var first = attachedFirst!;
        var second = attachedSecond!;
        const uint header = 0x02007000, events = 0x02007100, objects = 0x02007200;
        for (uint i = header; i < objects + 40; i++) Memory.Write8(i, 0);
        Memory.Write32(header, 0x12345678); // Unrelated header member survives cloning.
        Memory.Write32(header + 8, events);
        Memory.Write8(events, 77); // Unrelated event data survives cloning.
        Memory.Write8(events + 3, 1);
        Memory.Write32(events + 12, objects);
        Memory.Write8(objects + 2, 1);
        Memory.Write16(objects + 4, 77);
        first.OverworldEncounters.DeclareManual(new(0x123456), new(17, 25, 10, new(4, 5)) { Shiny = true, MovementRangeX = 2 });
        second.OverworldEncounters.DeclareManual(new(0x123456), new(18, 26, 12, new(6, 7)));
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
        {
            uint result = first.Functions.Call(context, "ADMG_ComposeMapObjectHeader", 0x123456, header);
            Assert.NotEqual(header, result);
            uint composedEvents = layout.Struct("MapHeader").Access("events").ReadUInt(result);
            Assert.Equal(3u, layout.Struct("MapEvents").Access("objectEventCount").ReadUInt(composedEvents));
            uint rows = layout.Struct("MapEvents").Access("objectEvents").ReadUInt(composedEvents);
            uint Read(int index, string field) => layout.Struct("ObjectEventTemplate").Access(field).ReadUInt(rows + (uint)(40 * index));
            Assert.Equal(1u, Read(0, "localId"));
            Assert.Equal(77u, Read(0, "graphicsId"));
            var added = Enumerable.Range(1, 2).ToDictionary(i => Read(i, "localId"));
            int index = added[17];
            Assert.Equal(25u | 16384u | 8192u, Read(index, "graphicsId"));
            Assert.Equal(10u, Read(index, "trainerRange_berryTreeId"));
            Assert.Equal(9u, Read(index, "trainerType"));
            Assert.Equal((4u, 5u), (Read(index, "x"), Read(index, "y")));
            Assert.Equal(0u, Read(index, "script"));
            Assert.Equal(result, (uint)first.Functions.Call(context, "ADMG_ComposeMapObjectHeader", 0x123456, header));
            Assert.Equal(header, (uint)first.Functions.Call(context, "ADMG_ComposeMapObjectHeader", 42, header));
            Assert.Equal(1, Memory.Read8(events + 3));

            // A soft reset keeps the declarations and the composed header: the mods don't load again to declare them
            foreach (var game in new[] { first, second })
                typeof(Mod).GetMethod("OnResetting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(game.Mod), null);
            Assert.Equal(result, (uint)first.Functions.Call(context, "ADMG_ComposeMapObjectHeader", 0x123456, header));
            Assert.NotNull(NativeMemory.OwnerOf(result));
            Assert.Equal(3u, layout.Struct("MapEvents").Access("objectEventCount").ReadUInt(composedEvents));
        });
    }

    [Fact]
    public void DuplicateNativeLocalIdIsRejectedRatherThanReplacingItsScriptAndFlagOwner()
    {
        Relocations.Reset();
        var native = Native("recipe38-map-template-collision");
        ExpansionGame? attached = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), TemplateLayout("recipe38-map-template-collision"), native.Binding, false));
        Assert.Empty(session.Errors);
        Assert.True(ModSession.IsLoaded(session[0]));
        var game = attached!;
        const uint header = 0x02007400, events = 0x02007500, objects = 0x02007600;
        for (uint i = header; i < objects + 40; i++) Memory.Write8(i, 0);
        Memory.Write32(header + 8, events); Memory.Write8(events + 3, 1); Memory.Write32(events + 12, objects);
        Memory.Write8(objects + 2, 17);
        game.OverworldEncounters.DeclareManual(new(3), new(17, 25, 10, new(4, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => game.OverworldEncounters.DeclareManual(new(3), new(127, 25, 10, new(4, 5))));
        Assert.Throws<ArgumentOutOfRangeException>(() => game.OverworldEncounters.DeclareManual(new(3), new(18, 70001, 10, new(4, 5))));
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            Assert.Contains("local ID 17", Assert.Throws<InvalidOperationException>(() => game.Functions.Call(context, "ADMG_ComposeMapObjectHeader", 3, header)).ToString()));
        Assert.Equal(1, Memory.Read8(events + 3));
    }
}
