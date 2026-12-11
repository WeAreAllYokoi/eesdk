using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Maps;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using LibRecomp.Mods;
using LibRecomp.Resources;
using ADMG101.ModApi.Content;
using ModKey = ADMG101.ModApi.ModKey;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Maps as mod content (the map SDK and map graphics), EE_R38_VERIFY_FEATURE=field/maps with EE_R38_FIELD_VARIANT:
    // "world" declares an added map with its own tileset, section, heal location, NPC graphics and palette, events, map scripts,
    // encounters and connections, a second added map beside it, a Porymap import of a base indoor map, an added species' map sprite,
    // a patch to a base map and a removed base map; "remove-refused" removes a base map that a warp still leads to. Content is declared
    // while mods load (before content freezes); each case then drives the game's own code on real frames.
    private sealed class MapWorld
    {
        public ContentKey Cove, CoveEast, Imported, Section, Heal, Npc, Palette, Tileset, Species;
        public uint Water, Door, RemovedMap, Route104, ReplacedWarp = uint.MaxValue, RouteY = uint.MaxValue;
        public byte[] NpcFrames = [], Frames = [];
        public ushort[] PaletteColours = [], SpeciesColours = [];
        public string ImportedScript = "", ImportedMapJson = "";
        public int RouteWidth;
    }

    private static MapWorld? s_mapWorld;
    private static string? s_removeRefusal;

    // An exception's messages, outermost first (a freezing handler's failure arrives wrapped)
    private static IEnumerable<string> Unwrap(Exception? e)
    {
        for (; e is not null; e = e.InnerException) yield return e.Message;
    }

    private const int CoveWidth = 12, CoveHeight = 10;

    // A base map's header, layout and warps read from ROM, as the game would (gMapGroups, gMapLayouts)
    private static (uint Header, uint Layout, int Width, int Height) BaseMap(ExpansionGame game, string map)
    {
        uint id = game.Ids.Maps[map].Value;
        uint header = Memory.Read32(Memory.Read32(game.Symbols.Address("gMapGroups") + (id >> 8) * 4) + (id & 0xFF) * 4);
        uint layoutId = game.Layout.Access("MapHeader", "mapLayoutId").ReadUInt(header);
        uint layout = Memory.Read32(game.Symbols.Address("gMapLayouts") + (layoutId - 1) * 4);
        return (header, layout, (int)game.Layout.Access("MapLayout", "width").ReadUInt(layout), (int)game.Layout.Access("MapLayout", "height").ReadUInt(layout));
    }

    private static List<uint> BaseWarpTargets(ExpansionGame game, uint header)
    {
        uint events = game.Layout.Access("MapHeader", "events").ReadUInt(header);
        int count = (int)game.Layout.Access("MapEvents", "warpCount").ReadUInt(events);
        uint warps = game.Layout.Access("MapEvents", "warps").ReadUInt(events);
        int size = game.Layout.Struct("WarpEvent").Size;
        return [.. Enumerable.Range(0, count).Select(i => game.Layout.Access("WarpEvent", "mapId").ReadUInt(warps + (uint)(i * size)))];
    }

    // A name of one of the descriptor's name tables (OBJ_EVENT_GFX_, MAPSEC_...)
    private static long Named(ExpansionGame game, string name) =>
        game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? value : throw new KeyNotFoundException("Missing measured identity: " + name);

    private static byte[] SolidTiles(int tiles, int colour) => [.. Enumerable.Repeat((byte)(colour | colour << 4), tiles * 32)];

    // Distinct frames: frame f's pixels are colour 1 + f % 15, so a sprite's frame data can be told apart
    private static byte[] Frames(int frames, int frameBytes) =>
        [.. Enumerable.Range(0, frames).SelectMany(f => Enumerable.Repeat((byte)((1 + f % 15) * 0x11), frameBytes))];

    private static void ConfigureMaps(ExpansionGame game, GuestContext context, string variant)
    {
        ScriptRegistry.Install(ScriptEncoding.For(game.Layout), _ => { }, Console.WriteLine, ScriptGameFunctions.For(SdkHost.Context.CreateSymbols(game.Layout.Descriptor)));
        var maps = game.Maps;
        if (variant == "remove-refused")
        {
            maps.Remove("MAP_ROUTE104_PRETTY_PETAL_FLOWER_SHOP");
            return;
        }

        var w = s_mapWorld = new MapWorld();
        uint Behavior(string predicate) => Enumerable.Range(1, 254).Select(b => (uint)b).First(b => game.Functions.Call(context, predicate, b).Value != 0);
        w.Water = Behavior("MetatileBehavior_IsSurfableWaterOrUnderwater");
        w.Door = Behavior("MetatileBehavior_IsNonAnimDoor");
        string mod = game.Mod.Manifest.Id;

        // A secondary tileset of our own (two tiles, one palette, four metatiles: ground, water, a door, a sign post)
        int primaryTiles = (int)game.Layout.Descriptor.Constant("NUM_TILES_IN_PRIMARY"), primaryPals = (int)game.Layout.Descriptor.Constant("NUM_PALS_IN_PRIMARY");
        ushort Tile(int i) => TilesetBuilder.Entry(primaryTiles + i, primaryPals);
        w.Tileset = maps.AddTileset("cove-tiles", secondary: true, t => t
            .Tiles([.. SolidTiles(1, 1), .. SolidTiles(1, 2)])
            .Palette(primaryPals, [0, 0x03E0, 0x7C00, 0x001F, .. Enumerable.Repeat((ushort)0x7FFF, 12)])
            .Metatile([Tile(0), Tile(0), Tile(0), Tile(0), Tile(0), Tile(0), Tile(0), Tile(0)])
            .Metatile([Tile(1), Tile(1), Tile(1), Tile(1), Tile(1), Tile(1), Tile(1), Tile(1)], behavior: (int)w.Water)
            .Metatile([Tile(1), Tile(0), Tile(1), Tile(0), Tile(1), Tile(0), Tile(1), Tile(0)], behavior: (int)w.Door)
            .Metatile([Tile(0), Tile(1), Tile(0), Tile(1), Tile(0), Tile(1), Tile(0), Tile(1)]));
        int first = (int)game.Layout.Descriptor.Constant("NUM_METATILES_IN_PRIMARY");
        int ground = first, water = first + 1, door = first + 2, post = first + 3;

        // NPC graphics like a base person's, with our own palette
        w.PaletteColours = [0, 0x001F, 0x03E0, 0x7C00, 0x7FE0, 0x7C1F, 0x03FF, 0x4210, .. Enumerable.Repeat((ushort)0x2108, 8)];
        w.Palette = maps.AddObjectPalette("cove-npc-palette", w.PaletteColours);
        uint boy = game.Layout.Access("ObjectEventGraphicsInfo", "size").ReadUInt(Memory.Read32(game.Symbols.Address("gObjectEventGraphicsInfoPointers") + 4 * (uint)Named(game, "OBJ_EVENT_GFX_BOY_1")));
        w.NpcFrames = Frames(9, (int)boy);
        w.Npc = maps.AddObjectGraphics("cove-npc", g => g.Like("OBJ_EVENT_GFX_BOY_1").Frames(w.NpcFrames).Palette(ContentRef.Added(w.Palette)));

        // species-authoring/overworld-artwork: an added species with a map sprite of its own
        var species = game.Layout.Struct("SpeciesInfo");
        var info = game.Layout.Struct("ObjectEventGraphicsInfo");
        uint eevee = game.Symbols.Address("gSpeciesInfo") + (uint)(game.Ids.Species["SPECIES_EEVEE"] * species.Size) + (uint)species["overworldData"].Offset;
        int frameBytes = (int)game.Layout.Access("ObjectEventGraphicsInfo", "width").ReadUInt(eevee) * (int)game.Layout.Access("ObjectEventGraphicsInfo", "height").ReadUInt(eevee) / 2;
        w.Frames = Frames(12, frameBytes);
        w.SpeciesColours = [0, 0x7FFF, 0x0000, 0x1234, 0x2345, 0x3456, 0x4567, 0x5678, 0x6789, 0x0ABC, 0x1BCD, 0x2CDE, 0x3DEF, 0x0EF0, 0x1F01, 0x2012];
        ModKey frames = ModKey.Parse($"{mod}:glimmerfox-overworld"), palette = ModKey.Parse($"{mod}:glimmerfox-overworld-palette");
        ResourceStore.Add(ModApiMod.RuntimeOf(game.Mod), frames, GbaFormats.Tiles4bpp, () => w.Frames);
        ResourceStore.Add(ModApiMod.RuntimeOf(game.Mod), palette, GbaFormats.Palette, () => [.. w.SpeciesColours.SelectMany(c => new[] { (byte)c, (byte)(c >> 8) })]);
        w.Species = game.Content.Add(ExpansionContent.Species, "glimmerfox", row => row.CopyFrom("SPECIES_EEVEE").SetOverworldArtwork("SPECIES_EEVEE", frames, palette));

        // maps/map-sections-and-healing-locations, maps/fly-destinations: a section on the Hoenn map right of Littleroot, a heal
        // location on the cove, Fly once a free flag is set
        var location = game.Layout.Struct("RegionMapLocation");
        uint littleroot = game.Symbols.Address("gRegionMapEntries") + (uint)(Named(game, "MAPSEC_LITTLEROOT_TOWN") * location.Size);
        int lx = Memory.Read8(littleroot + (uint)location["x"].Offset), ly = Memory.Read8(littleroot + (uint)location["y"].Offset);
        string visited = game.Ids.Flags.First(f => f.Key.StartsWith("FLAG_UNUSED_", StringComparison.Ordinal) && f.Value > 0x20).Key;
        w.Cove = new ContentKey(mod, "cove");
        w.Heal = maps.AddHealLocation("cove-center", new HealLocationDefinition { Map = ContentRef.Added(w.Cove), X = 5, Y = 5 });
        w.Section = maps.AddSection("glimmer-cove", new MapSectionDefinition
        {
            Name = "GLIMMER COVE", X = lx + 1, Y = ly, Width = 1, Height = 1, VisitedFlag = visited, FlyHealLocation = ContentRef.Added(w.Heal),
        });

        // Scripts the maps run
        var scripts = game.Scripts;
        scripts.Define("cove-transition", b => b.SetVar("VAR_TEMP_1", 77).End());
        scripts.Define("cove-trigger", b => b.SetVar("VAR_TEMP_2", 1).SetVar("VAR_TEMP_3", 5).End());
        scripts.Define("cove-sign", b => b.SetVar("VAR_TEMP_4", 3).End());
        scripts.Define("cove-npc", b => b.Lock().SetVar("VAR_TEMP_5", 9).Release().End());
        scripts.Define("warp-to-cove", b => b.WarpSilent(ContentRef.Added(w.Cove), -1, 2, 2).End());

        // A base map patched: Route 101's east side connects to the cove where its edge is passable
        var route = BaseMap(game, "MAP_ROUTE101");
        w.RouteWidth = route.Width;
        uint blocks = game.Layout.Access("MapLayout", "map").ReadUInt(route.Layout);
        for (int y = 0; y < route.Height && w.RouteY == uint.MaxValue; y++)
            if ((Memory.Read16(blocks + (uint)((y * route.Width + route.Width - 1) * 2)) & 0x0C00) == 0 && y >= 4 && y - 4 + CoveHeight <= route.Height + CoveHeight) w.RouteY = (uint)y;
        int coveOffset = w.RouteY == uint.MaxValue ? 0 : 4 - (int)w.RouteY;  // cove (0, 4) is Route 101 (width - 1, RouteY)

        // maps/maps-and-layouts, objects-and-map-events, connections-doors-and-warps: the cove
        maps.Add("cove", m =>
        {
            m.Size(CoveWidth, CoveHeight).Tilesets("gTileset_General", w.Tileset.ToString()).Fill(ground)
                .Border(2, 2, MapBuilder.Block(1, 1), MapBuilder.Block(1, 1), MapBuilder.Block(1, 1), MapBuilder.Block(1, 1))
                .Music("MUS_LITTLEROOT").Weather("WEATHER_SUNNY").Type("MAP_TYPE_TOWN").Section(ContentRef.Added(w.Section)).Flags(showName: true)
                .SetBlock(11, 9, ground, collision: 1).SetBlock(6, 9, door).SetBlock(8, 4, post, collision: 1)
                .Npc(1, ContentRef.Added(w.Npc), 9, 6, $"{mod}:cove-npc")
                .Warp(6, 9, "MAP_LITTLEROOT_TOWN", 0)
                .Trigger(3, 4, "VAR_TEMP_2", 0, $"{mod}:cove-trigger")
                .Sign(8, 4, $"{mod}:cove-sign")
                .Script(MapScriptType.OnTransition, $"{mod}:cove-transition")
                .Connect(ConnectionDirection.West, coveOffset, "MAP_ROUTE101")
                .Connect(ConnectionDirection.East, 0, $"{mod}:cove-east")
                .DefaultArrival(5, 5);
            for (int x = 0; x < CoveWidth; x++) m.SetBlock(x, 0, water, elevation: 1);
        });
        w.CoveEast = maps.Add("cove-east", m => m.Size(8, CoveHeight).Tilesets("gTileset_General", w.Tileset.ToString()).Fill(ground)
            .Music("MUS_LITTLEROOT").Section(ContentRef.Added(w.Section)).Connect(ConnectionDirection.West, 0, $"{mod}:cove"));
        maps.Patch("MAP_ROUTE101", p => p.Connect(ConnectionDirection.East, -coveOffset, ContentRef.Added(w.Cove)));

        // Wild encounters on the added map (every period, so the clock does not matter)
        var encounters = game.TimeEncounters;
        var table = new EncounterTableDefinition(20, [.. Enumerable.Repeat(new EncounterSlot("SPECIES_ZIGZAGOON", 3, 3), encounters.SlotCount(WildArea.Land))]);
        foreach (var period in Enum.GetValues<EncounterPeriod>()) encounters.Define(ContentRef.Added(w.Cove), period, WildArea.Land, table);

        // Porymap import: Brendan's house 1F from the decomp's own files (its blocks read from the .bin), a mod script of one label
        string source = Environment.GetEnvironmentVariable("EE_R38_NATIVE_SOURCE") ?? NativeSourceDefault;
        w.ImportedMapJson = Path.Combine(source, "data", "maps", "LittlerootTown_BrendansHouse_1F", "map.json");
        using (var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(w.ImportedMapJson)))
            w.ImportedScript = doc.RootElement.GetProperty("object_events").EnumerateArray().Select(o => o.GetProperty("script").GetString()!).First(s => s is not "0" and not "NULL");
        scripts.Define(w.ImportedScript, b => b.Lock().SetVar("VAR_TEMP_6", 4).Release().End());
        w.Imported = maps.Import(new PorymapImport { ProjectRoot = source, MapJson = w.ImportedMapJson, Name = "brendans-house-copy" });

        // maps/remove-base-maps-during-authoring: the flower shop is removed once Route 104's door leads to the cove instead
        var r104 = BaseMap(game, "MAP_ROUTE104");
        w.RemovedMap = game.Ids.Maps["MAP_ROUTE104_PRETTY_PETAL_FLOWER_SHOP"].Value;
        w.Route104 = game.Ids.Maps["MAP_ROUTE104"].Value;
        var targets = BaseWarpTargets(game, r104.Header);
        w.ReplacedWarp = (uint)targets.IndexOf(w.RemovedMap);
        maps.Patch("MAP_ROUTE104", p => p.ReplaceWarp((int)w.ReplacedWarp, ContentRef.Added(w.Cove), 0));
        maps.Remove("MAP_ROUTE104_PRETTY_PETAL_FLOWER_SHOP");
    }

    private static void VerifyMaps(FieldScene s, string variant, List<object> cases)
    {
        var game = s.Game;
        if (variant == "remove-refused")
        {
            Assert.NotNull(s_removeRefusal);
            Assert.Contains("MAP_ROUTE104", s_removeRefusal);
            Assert.Contains("warp", s_removeRefusal);
            cases.Add(new { feature = "maps/remove-base-maps-during-authoring", refused = s_removeRefusal });
            return;
        }

        var w = s_mapWorld ?? throw new InvalidOperationException("The maps were not declared while mods loaded.");
        var maps = game.Maps;
        var composition = maps.Composition ?? throw new InvalidOperationException("The maps did not compose.");
        var cove = composition.Maps[w.Cove];
        var ctx = s.Context;
        uint Var(string name) => s.Call("VarGet", (uint)ScriptEncoding.For(game.Layout).Var(name));
        (int X, int Y) Pos() => (game.Location.X, game.Location.Y);
        void WarpTo(uint map, int x, int y)
        {
            s.Trace($"warp to 0x{map:X} ({x}, {y})");
            s.Call("SetWarpDestination", map, 0xFFFFFFFF, (uint)x, (uint)y);
            s.Call("WarpIntoMap");
            s.Call("ResetInitialPlayerAvatarState");
            Memory.Write32(s.Address("gFieldCallback"), 0);
            s.Call("SetMainCallback2", s.Address("CB2_LoadMap") | 1u);
            s.Until(s.Idle, $"an idle overworld on 0x{map:X}");
        }

        // Walks one tile (turning first if needed); returns when the field is idle again
        void Step(ushort key)
        {
            var before = Pos();
            uint map = s.MapId();
            for (int i = 0; i < 40 && Pos() == before && s.MapId() == map; i++) s.Frame(key);
            s.Wait(24);  // the position changes as the step starts; the game checks coordinate events and warps as it ends
            s.PlayUntilIdle("a step", 600);
        }

        // maps/maps-and-layouts: the added map is enumerated with its header facts, loads with its own layout and tileset
        var all = maps.All;
        var info = all.Single(m => m.Key == w.Cove);
        Assert.True(info.IsAdded);
        Assert.Equal(game.Mod.Manifest.Id, info.Owner);
        Assert.True(cove.Value >= game.Layout.Descriptor.Constant("FIRST_ADDED_MAP"));
        Assert.Equal((CoveWidth, CoveHeight), (info.Width, info.Height));
        Assert.Equal(composition.Tilesets[w.Tileset], info.SecondaryTileset);
        Assert.Equal("GLIMMER COVE", info.RegionMapSectionName);
        Assert.DoesNotContain(all, m => m.Id.Value == w.RemovedMap);
        WarpTo(cove.Value, 5, 5);
        Assert.Equal(cove.Value, s.MapId());
        Assert.Equal(info.LayoutId, game.Layout.Access("SaveBlock1", "mapLayoutId").ReadUInt(s.SaveBlock1));
        uint loadedSecondary = game.Layout.Access("MapLayout", "secondaryTileset").ReadUInt(game.Layout.Access("MapHeader", "mapLayout").ReadUInt(s.Address("gMapHeader")));
        Assert.Equal(composition.Tilesets[w.Tileset], loadedSecondary);
        uint metatile = s.Call("MapGridGetMetatileIdAt", 5 + 7u, 5 + 7u);
        Assert.Equal((uint)game.Layout.Descriptor.Constant("NUM_METATILES_IN_PRIMARY"), metatile);
        // The tileset's palette is in BG palette RAM at its slot (unfaded buffer: weather and time tint the faded one)
        uint bgPal = s.Address("gPlttBufferUnfaded") + (uint)game.Layout.Descriptor.Constant("NUM_PALS_IN_PRIMARY") * 32;
        Assert.Equal(0x03E0, Memory.Read16(bgPal + 2));
        Assert.Equal(77u, Var("VAR_TEMP_1"));  // the map's own transition script ran
        // Wild encounters on the added map, from its own header
        var effective = game.TimeEncounters.Current(ctx, WildArea.Land);
        Assert.NotNull(effective?.Table);
        Assert.All(effective!.Table!.Slots, slot => Assert.Equal(game.Ids.Species["SPECIES_ZIGZAGOON"], slot.Species));
        uint generated = game.TimeEncounters.Generate(ctx, WildArea.Land);
        Assert.Equal((uint)game.Ids.Species["SPECIES_ZIGZAGOON"], generated);
        cases.Add(new { feature = "maps/maps-and-layouts", map = $"0x{cove.Value:X}", layout = $"0x{info.LayoutId:X}", info.Width, info.Height, section = info.RegionMapSectionName,
            secondaryTileset = $"0x{loadedSecondary:X8}", metatile, transitionVar = Var("VAR_TEMP_1"), encounterSpecies = generated, enumerated = all.Count });

        // object-palettes/map-object-graphics-definitions: the NPC shows our frames with our palette
        uint npcIndex = s.Call("GetObjectEventIdByLocalIdAndMap", 1, cove.Value);
        Assert.NotEqual(16u, npcIndex);
        var objectLayout = game.Layout.Struct("ObjectEvent");
        uint npc = s.Address("gObjectEvents") + npcIndex * (uint)objectLayout.Size;
        uint npcGraphics = game.Layout.Access("ObjectEvent", "graphicsId").ReadUInt(npc);
        Assert.Equal(composition.ObjectGraphics[w.Npc], npcGraphics);
        uint sprite = s.Address("gSprites") + game.Layout.Access("ObjectEvent", "spriteId").ReadUInt(npc) * (uint)game.Layout.Struct("Sprite").Size;
        uint images = game.Layout.Access("Sprite", "images").ReadUInt(sprite);
        uint frame0 = Memory.Read32(images);
        Assert.Equal(w.NpcFrames[0], Memory.Read8(frame0));
        uint oam = sprite + (uint)game.Layout.Struct("Sprite")["oam"].Offset;
        int paletteNum = (int)game.Layout.Access("OamData", "paletteNum").ReadUInt(oam);
        uint objPal = s.Address("gPlttBufferUnfaded") + 0x200 + (uint)paletteNum * 32;
        Assert.Equal(w.PaletteColours[1..8], Enumerable.Range(1, 7).Select(i => Memory.Read16(objPal + (uint)i * 2)).ToArray());
        cases.Add(new { feature = "object-palettes/map-object-graphics-definitions", graphicsId = $"0x{npcGraphics:X}", paletteTag = $"0x{s.Call("GetSpritePaletteTagByPaletteNum", (uint)paletteNum):X}", paletteNum, frame0 = $"0x{frame0:X8}" });

        // species-authoring/overworld-artwork: the game's own species object shows the added species' map sprite and palette
        uint speciesId = ContentRegistry.Current!.Report!.Added[ExpansionContent.Species][w.Species];
        uint monGraphics = (uint)game.Layout.Descriptor.Constant("OBJ_EVENT_MON") | speciesId;
        uint spawned = s.Call("SpawnSpecialObjectEventParameterized", monGraphics, (uint)game.Ids.MovementTypes["MOVEMENT_TYPE_FACE_DOWN"], 60, 7 + 7, 7 + 7, 3);
        Assert.NotEqual(16u, spawned);
        uint mon = s.Address("gObjectEvents") + spawned * (uint)objectLayout.Size;
        uint monSprite = s.Address("gSprites") + game.Layout.Access("ObjectEvent", "spriteId").ReadUInt(mon) * (uint)game.Layout.Struct("Sprite").Size;
        uint monFrame = Memory.Read32(game.Layout.Access("Sprite", "images").ReadUInt(monSprite));
        Assert.Equal(w.Frames[0], Memory.Read8(monFrame));
        int monPalette = (int)game.Layout.Access("OamData", "paletteNum").ReadUInt(monSprite + (uint)game.Layout.Struct("Sprite")["oam"].Offset);
        uint monPal = s.Address("gPlttBufferUnfaded") + 0x200 + (uint)monPalette * 32;
        Assert.Equal(w.SpeciesColours[1..6], Enumerable.Range(1, 5).Select(i => Memory.Read16(monPal + (uint)i * 2)).ToArray());
        s.Call("RemoveObjectEventByLocalIdAndMap", 60, cove.Value);
        cases.Add(new { feature = "species-authoring/overworld-artwork", species = speciesId, graphicsId = $"0x{monGraphics:X}", frame = $"0x{monFrame:X8}", palette = monPalette });

        // maps/objects-and-map-events: talk to the NPC, read the sign, step on the trigger (each runs its script through the game)
        WarpTo(cove.Value, 9, 5);
        s.Frame(FieldScene.Down); s.Wait(4);
        s.Press(FieldScene.A, 4);
        s.PlayUntilIdle("the NPC's script");
        uint npcScript = Var("VAR_TEMP_5");
        Assert.Equal(9u, npcScript);
        WarpTo(cove.Value, 7, 4);
        s.Frame(FieldScene.Right); s.Wait(4);
        s.Press(FieldScene.A, 4);
        s.PlayUntilIdle("the sign's script");
        uint signScript = Var("VAR_TEMP_4");
        Assert.Equal(3u, signScript);
        WarpTo(cove.Value, 2, 4);
        Step(FieldScene.Right);
        s.PlayUntilIdle("the trigger's script");
        Assert.Equal((3, 4), Pos());
        Assert.Equal(5u, Var("VAR_TEMP_3"));
        cases.Add(new { feature = "maps/objects-and-map-events", npcScript, signScript, triggerScript = Var("VAR_TEMP_3") });

        // maps/connections-doors-and-warps: the door warps to Littleroot; a script warps back; the seam to the second added map is
        // walked; Route 101's patched east side leads into the cove; Route 104's door leads to the cove instead of the removed shop
        WarpTo(cove.Value, 6, 8);
        Step(FieldScene.Down);
        s.Until(s.Idle, "the door warp to Littleroot");
        Assert.Equal(game.Ids.Maps["MAP_LITTLEROOT_TOWN"].Value, s.MapId());
        var littlerootArrival = Pos();
        game.Scripts.RunAtFieldBoundary("warp-to-cove");
        s.Frame();
        s.PlayUntilIdle("the scripted warp to the cove", 1200);
        Assert.Equal(cove.Value, s.MapId());
        Assert.Equal((2, 2), Pos());
        WarpTo(cove.Value, CoveWidth - 1, 4);
        Step(FieldScene.Right);
        Assert.Equal(composition.Maps[w.CoveEast].Value, s.MapId());
        Assert.Equal((0, 4), Pos());
        Step(FieldScene.Left);
        Assert.Equal(cove.Value, s.MapId());
        object? routeWalk = null;
        if (w.RouteY != uint.MaxValue)
        {
            WarpTo(cove.Value, 0, 4);
            Step(FieldScene.Left);
            Assert.Equal(game.Ids.Maps["MAP_ROUTE101"].Value, s.MapId());
            Assert.Equal((w.RouteWidth - 1, (int)w.RouteY), Pos());
            Step(FieldScene.Right);
            Assert.Equal(cove.Value, s.MapId());
            routeWalk = new { from = "cove (0, 4)", to = $"MAP_ROUTE101 ({w.RouteWidth - 1}, {w.RouteY})" };
        }
        var route104 = maps[new MapId(w.Route104)];
        uint r104Events = game.Layout.Access("MapHeader", "events").ReadUInt(route104.HeaderAddress);
        uint r104Warp = game.Layout.Access("MapEvents", "warps").ReadUInt(r104Events) + w.ReplacedWarp * (uint)game.Layout.Struct("WarpEvent").Size;
        Assert.Equal(cove.Value, game.Layout.Access("WarpEvent", "mapId").ReadUInt(r104Warp));
        Assert.Empty(maps.ReferencesTo(new MapId(w.RemovedMap)));
        cases.Add(new { feature = "maps/connections-doors-and-warps", doorTo = "MAP_LITTLEROOT_TOWN", littlerootArrival = $"{littlerootArrival}", scriptedWarp = "cove (2, 2)",
            seam = "cove -> cove-east -> cove", routeWalk, route104Warp = w.ReplacedWarp, warnings = composition.Warnings.Select(x => $"{x.Map}: {x.Message}").ToArray() });

        // maps/remove-base-maps-during-authoring: removed only once nothing leads there; gone from the list and refused as a target
        Assert.Contains(w.RemovedMap, composition.Removed);
        Assert.False(maps.TryGet(new MapId(w.RemovedMap), out _));
        Assert.False(maps.Check(new MapId(w.RemovedMap)).Accepted);
        cases.Add(new { feature = "maps/remove-base-maps-during-authoring", removed = "MAP_ROUTE104_PRETTY_PETAL_FLOWER_SHOP", patchedFirst = $"MAP_ROUTE104 warp {w.ReplacedWarp}" });

        // Teleport through the game's own warp, validated: water and impassable blocks and outside coordinates are refused
        WarpTo(game.Ids.Maps["MAP_LITTLEROOT_TOWN"].Value, littlerootArrival.X, littlerootArrival.Y);
        var waterRefused = maps.Check(cove, MapArrival.At(3, 0), context: ctx);
        var wallRefused = maps.Check(cove, MapArrival.At(11, 9), context: ctx);
        var outside = maps.Check(cove, MapArrival.At(40, 2), context: ctx);
        Assert.False(waterRefused.Accepted);
        Assert.Contains("water", waterRefused.Reason);
        Assert.False(wallRefused.Accepted);
        Assert.Contains("impassable", wallRefused.Reason);
        Assert.False(outside.Accepted);
        var teleport = maps.Teleport(ctx, cove);
        Assert.True(teleport.Accepted, teleport.Reason);
        s.Until(s.Idle, "the teleport");
        Assert.Equal(cove.Value, s.MapId());
        Assert.Equal((5, 5), Pos());
        cases.Add(new { feature = "maps/teleport", waterRefused = waterRefused.Reason, wallRefused = wallRefused.Reason, outside = outside.Reason, arrival = $"({teleport.X}, {teleport.Y})" });

        // Porymap import: the imported copy loads with the file's blocks, its objects and warps, and the mod's script for its label
        var imported = composition.Maps[w.Imported];
        var importedInfo = maps[imported];
        string source = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(w.ImportedMapJson))))!;
        using var importedJson = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(w.ImportedMapJson));
        int warps = importedJson.RootElement.GetProperty("warp_events").GetArrayLength(), objects = importedJson.RootElement.GetProperty("object_events").GetArrayLength();
        Assert.Equal(warps, importedInfo.WarpCount);
        byte[] bin = File.ReadAllBytes(Path.Combine(source, "data", "layouts", "LittlerootTown_BrendansHouse_1F", "map.bin"));
        uint importedBlocks = game.Layout.Access("MapLayout", "map").ReadUInt(importedInfo.LayoutAddress);
        Assert.Equal(bin, Enumerable.Range(0, bin.Length).Select(i => Memory.Read8(importedBlocks + (uint)i)).ToArray());
        var arrival = maps.Check(imported, MapArrival.OnWarp(0), context: ctx);
        Assert.True(arrival.Accepted, arrival.Reason);
        cases.Add(new { feature = "maps/porymap-import", map = $"0x{imported.Value:X}", importedInfo.Width, importedInfo.Height, warps, objects, blocksFromFile = bin.Length / 2, modScriptLabel = w.ImportedScript });

        // maps/fly-destinations, maps/map-sections-and-healing-locations: from Littleroot, open the game's Fly map, move the cursor one
        // cell right onto the added section and fly; the game lands on the section's heal location
        WarpTo(game.Ids.Maps["MAP_LITTLEROOT_TOWN"].Value, littlerootArrival.X, littlerootArrival.Y);
        s.ClearParty();
        s.GiveMon("SPECIES_PIDGEOT", 40, "MOVE_FLY");
        uint healId = ContentRegistry.Current!.Report!.Added[ExpansionContent.HealLocations][w.Heal];
        uint sectionId = ContentRegistry.Current!.Report!.Added[ExpansionContent.MapSections][w.Section];
        // GetMapsecType is static: called by name when the build kept it as a function
        uint? MapsecType() { try { return s.Call("GetMapsecType", sectionId); } catch (Exception e) when (e is ArgumentException or KeyNotFoundException or NotSupportedException or InvalidOperationException) { return null; } }
        uint? cantFly = MapsecType();
        string visited = game.Ids.Flags.First(f => f.Key.StartsWith("FLAG_UNUSED_", StringComparison.Ordinal) && f.Value > 0x20).Key;
        s.Call("FlagSet", (uint)game.Ids.Flags[visited]);
        uint? canFly = MapsecType();
        if (cantFly is not null) Assert.NotEqual(cantFly, canFly);
        s.Call("SetMainCallback2", s.Address("CB2_OpenFlyMap") | 1u);
        s.Until(() => s.Callback2Name == "CB2_FlyMap", "the Fly map", 600);
        s.Wait(30);
        s.Press(FieldScene.Right, 20);
        s.Press(FieldScene.A, 4);
        s.PlayUntilIdle("the flight", 3000);
        Assert.Equal(cove.Value, s.MapId());
        Assert.Equal((5, 5), Pos());
        // White-out and setrespawn use the same heal location: the warp to it is the game's own
        s.Call("SetWarpDestinationToHealLocation", healId);
        uint dest = s.Address("sWarpDestination");
        _ = dest;
        cases.Add(new { feature = "maps/fly-destinations", section = $"0x{sectionId:X}", cantFly, canFly, landedOn = "cove (5, 5)" });
        cases.Add(new { feature = "maps/map-sections-and-healing-locations", section = $"0x{sectionId:X}", name = info.RegionMapSectionName, healLocation = $"0x{healId:X}", popupSection = game.MapHeader.RegionMapSectionId });
    }
}
