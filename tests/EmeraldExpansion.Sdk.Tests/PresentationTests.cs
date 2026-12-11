using ADMG101.Gen3Field;
using AGBModern;
using LibRecomp.Mods;
using ADMG101.ModApi.Presentation;
using EmeraldExpansion.Sdk.Presentation;
using ModKey = ADMG101.ModApi.ModKey;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The field presentation readers over synthetic RAM and cartridge data, laid out as the Expansion source lays the structs out
/// (the pinned ones) and as build 46's compiler measured the rest, and checked against what the game's own functions
/// would return for the same memory (src/fieldmap.c, src/field_camera.c, src/sprite.c).
/// </summary>
public sealed class PresentationTests : IDisposable
{
    // RAM and cartridge no other test uses
    private const uint Ewram = 0x02030000;
    private const int EwramBytes = 0xC000;
    private const uint Iwram = 0x03005000;
    private const int IwramBytes = 0x900;
    private const uint Rom = 0x08600000;
    private const int RomBytes = 0x8000;

    private const uint Main = Iwram;
    private const uint SaveBlock1Ptr = Iwram + 0x800;
    private const uint ObjectEvents = Ewram;
    private const uint PlayerAvatar = Ewram + 0x400;
    private const uint MapHeader = Ewram + 0x500;
    private const uint Sprites = Ewram + 0x600;
    private const uint BackupMapLayout = Ewram + 0x1800;
    private const uint BackupMapData = Ewram + 0x2000;
    private const uint SaveBlock1 = Ewram + 0x7000;
    private const uint CameraOffset = Ewram + 0xB000;
    private const uint FieldCamera = Ewram + 0xB010;
    private const uint TotalCameraX = Ewram + 0xB030;
    private const uint SpriteCoordX = Ewram + 0xB034;
    private const uint HorizontalPan = Ewram + 0xB038;
    private const uint PaletteFade = Ewram + 0xB040;
    private const uint Tasks = Ewram + 0xB100;          // 16 tasks of 64 bytes in build 46, to 0xB500
    private const uint Windows = Ewram + 0xB500;
    private const uint MessageBoxMode = Ewram + 0xB700;
    private const uint PlttBufferUnfaded = Ewram + 0xB800;

    private const uint Layout = Rom;
    private const uint Primary = Rom + 0x100;
    private const uint Secondary = Rom + 0x200;
    private const uint Cells = Rom + 0x1000;
    private const uint Border = Rom + 0x2000;
    private const uint PrimaryMetatiles = Rom + 0x3000;
    private const uint PrimaryAttributes = Rom + 0x4000;
    private const uint SecondaryMetatiles = Rom + 0x5000;
    private const uint SecondaryAttributes = Rom + 0x6000;
    private const uint MapGroups = Rom + 0x7000;
    private const uint NeighbourHeader = Rom + 0x7200;
    private const uint NeighbourLayout = Rom + 0x7300;
    private const uint NeighbourCells = Rom + 0x7400;
    private const uint Connections = Rom + 0x7800;
    private const uint Anims = Rom + 0x7A00;

    private static readonly Dictionary<string, uint> Symbols = new()
    {
        ["gMain"] = Main,
        ["gSaveBlock1Ptr"] = SaveBlock1Ptr,
        ["gSaveBlock2Ptr"] = SaveBlock1Ptr + 4,
        ["gPokemonStoragePtr"] = SaveBlock1Ptr + 8,
        ["gSaveBlock3Ptr"] = SaveBlock1Ptr + 12,
        ["gObjectEvents"] = ObjectEvents,
        ["gPlayerAvatar"] = PlayerAvatar,
        ["gMapHeader"] = MapHeader,
        ["gSprites"] = Sprites,
        ["gBackupMapLayout"] = BackupMapLayout,
        ["sBackupMapData"] = BackupMapData,
        ["gMapGroups"] = MapGroups,
        ["sFieldCameraOffset"] = CameraOffset,
        ["gFieldCamera"] = FieldCamera,
        ["gTotalCameraPixelOffsetX"] = TotalCameraX,
        ["gTotalCameraPixelOffsetY"] = TotalCameraX + 2,
        ["gSpriteCoordOffsetX"] = SpriteCoordX,
        ["gSpriteCoordOffsetY"] = SpriteCoordX + 2,
        ["sHorizontalCameraPan"] = HorizontalPan,
        ["sVerticalCameraPan"] = HorizontalPan + 2,
        ["gPaletteFade"] = PaletteFade,
        ["gTasks"] = Tasks,
        ["gWindows"] = Windows,
        ["sFieldMessageBoxMode"] = MessageBoxMode,
        ["sStartMenuWindowId"] = MessageBoxMode + 1,
        ["sMapNamePopupWindowId"] = MessageBoxMode + 2,
        ["gPlttBufferUnfaded"] = PlttBufferUnfaded,
    };

    private readonly ExpansionGame _game;

    public PresentationTests()
    {
        ExpansionSdk.RegisterTarget(Target.RomSha1);
        Clear();
        _game = PlacedSurface.Game(Symbols);
        Guest.U32(SaveBlock1Ptr, SaveBlock1);
        Guest.U32(MapHeader, Layout);   // gMapHeader.mapLayout
    }

    public void Dispose()
    {
        Clear();
        ExpansionSdk.ResetForTests();
    }

    private static void Clear()
    {
        Guest.Clear(Ewram, EwramBytes);
        Guest.Clear(Iwram, IwramBytes);
        Guest.Clear(Rom, RomBytes);
        Memory.VRAM.AsSpan(0, 0x8000).Clear();
    }

    // A member of a struct build 46 measures, bit-fields included
    private static void Put(string structName, string member, uint structAddress, uint value)
    {
        var field = FakeGame.Layout.Struct(structName)[member];
        uint address = structAddress + (uint)field.Offset;
        var bytes = Guest.At(address, field.Size);
        uint word = 0;
        for (int i = 0; i < field.Size; i++)
            word |= (uint)bytes[i] << (8 * i);
        uint mask = field.IsBitField ? (field.BitCount == 32 ? uint.MaxValue : (1u << field.BitCount) - 1) << field.BitShift : uint.MaxValue;
        word = (word & ~mask) | ((value << (field.IsBitField ? field.BitShift : 0)) & mask);
        for (int i = 0; i < field.Size; i++)
            bytes[i] = (byte)(word >> (8 * i));
    }

    private static uint Offset(string structName, string member) => (uint)FakeGame.Layout.Struct(structName)[member].Offset;

    // struct MapLayout (include/global.fieldmap.h:111-123) and struct Tileset (97-109), as the source lays them out
    private static void WriteLayout(uint layout, int width, int height, uint cells, bool frlg = false, int borderWidth = 0, int borderHeight = 0)
    {
        Guest.U32(layout, (uint)width);
        Guest.U32(layout + 4, (uint)height);
        Guest.U32(layout + 8, Border);
        Guest.U32(layout + 0x0C, cells);
        Guest.U32(layout + 0x10, Primary);
        Guest.U32(layout + 0x14, Secondary);
        Guest.Bytes(layout + 0x18, [(byte)(frlg ? 1 : 0), (byte)borderWidth, (byte)borderHeight]);
        Guest.U8(Primary + 1, 0);
        Guest.U32(Primary + 0x0C, PrimaryMetatiles);
        Guest.U32(Primary + 0x10, PrimaryAttributes);
        Guest.U8(Secondary + 1, 1);
        Guest.U32(Secondary + 0x0C, SecondaryMetatiles);
        Guest.U32(Secondary + 0x10, SecondaryAttributes);
    }

    // A 3×2 Emerald layout loaded into the grid: InitMap's band round it, every band cell MAPGRID_UNDEFINED
    private static void LoadEmeraldMap()
    {
        WriteLayout(Layout, 3, 2, Cells);
        Guest.U32(BackupMapLayout, 18);
        Guest.U32(BackupMapLayout + 4, 16);
        Guest.U32(BackupMapLayout + 8, BackupMapData);
        for (int i = 0; i < 18 * 16; i++)
            Guest.U16(BackupMapData + (uint)(i * 2), FieldMapGrid.Undefined);
        Cell(7, 7, 0x3405);    // metatile 5, collision 1, elevation 3
        Cell(8, 7, 0x4201);    // metatile 513 (secondary 1), elevation 4
        foreach (var (index, block) in new[] { (0, 0x10), (1, 0x11), (2, 0x12), (3, 0x13) })
            Guest.U16(Border + (uint)(index * 2), (ushort)block);
        Guest.U16(PrimaryAttributes + 5 * 2, 0x1023);     // behaviour 0x23, covered
        Guest.U16(SecondaryAttributes + 1 * 2, 0x2011);   // behaviour 0x11, split
        for (int i = 0; i < 8; i++)
            Guest.U16(PrimaryMetatiles + 5 * 16 + (uint)(i * 2), (ushort)(i + 1));
        Put("WarpData", "mapId", SaveBlock1 + Offset("SaveBlock1", "location"), new MapId(0, 16).Value);   // location: MAP_ROUTE101
    }

    private static void Cell(int x, int y, ushort block) => Guest.U16(BackupMapData + (uint)((x + 18 * y) * 2), block);

    [Fact]
    public void TheGridReadsCellsBorderAndAttributesAsTheGameDoes()
    {
        LoadEmeraldMap();
        Put("SaveBlock1", "mapLayoutId", SaveBlock1, 0x19);
        var grid = _game.Presentation.Map.TryReadGrid(out string? reason);
        Assert.Null(reason);
        Assert.NotNull(grid);
        Assert.Equal((new MapId(0, 16), 0x19u, Layout, 18, 16, 3, 2), (grid.Map, grid.LayoutId, grid.Layout, grid.Width, grid.Height, grid.LayoutWidth, grid.LayoutHeight));

        // A cell of the layout: MapGridGetMetatileIdAt, MapGridGetCollisionAt, MapGridGetElevationAt
        Assert.Equal((5, 1, 3), (grid.MetatileIdAt(7, 7), grid.CollisionAt(7, 7), grid.ElevationAt(7, 7)));
        Assert.Equal((513, 0, 4), (grid.MetatileIdAt(8, 7), grid.CollisionAt(8, 7), grid.ElevationAt(8, 7)));

        // An undefined band cell reads the border's metatile, collision 1 and elevation 0; outside the grid the border block with
        // MAPGRID_IMPASSABLE: index (x + 1) & 1 + ((y + 1) & 1) * 2
        Assert.Equal((0x13, 1, 0), (grid.MetatileIdAt(0, 0), grid.CollisionAt(0, 0), grid.ElevationAt(0, 0)));
        Assert.Equal(0x10 | 0x0C00, grid.BlockAt(-1, -1));
        Assert.Equal((0x10, 3), (grid.MetatileIdAt(-1, -1), grid.CollisionAt(-1, -1)));
        Assert.Equal(0x11, grid.MetatileIdAt(18, 15));

        // Primary below 512, secondary above; past 1024 MB_INVALID
        Assert.Equal(new MetatileAttributes(0x1023, 0x23, 1, 0, 0), grid.AttributesAt(7, 7));
        Assert.Equal(MetatileLayerType.Covered, grid.AttributesAt(7, 7).Layer);
        Assert.Equal(0x11, grid.AttributesAt(8, 7).Behavior);
        Assert.Equal(MetatileLayerType.Split, grid.AttributesAt(8, 7).Layer);
        Assert.Equal(MetatileAttributes.InvalidBehavior, grid.Tilesets.Attributes(1024).Behavior);
        Assert.Equal(512, grid.Tilesets.PrimaryCount);
        var tiles = new ushort[8];
        Assert.True(grid.Tilesets.TryGetTiles(5, tiles));
        Assert.Equal(new ushort[] { 1, 2, 3, 4, 5, 6, 7, 8 }, tiles);
        Assert.False(grid.Tilesets.TryGetTiles(1024, tiles));
    }

    [Fact]
    public void TheRevisionChangesWhenTheGameChangesTheMap()
    {
        LoadEmeraldMap();
        var map = _game.Presentation.Map;
        ulong first = map.TryReadGrid(out _)!.Revision;
        Assert.Equal(first, map.TryReadGrid(out _)!.Revision);

        // MapGridSetMetatileIdAt: an opened door keeps the elevation and swaps the metatile and collision
        Cell(7, 7, 0x3006);
        ulong opened = map.TryReadGrid(out _)!.Revision;
        Assert.NotEqual(first, opened);
        Cell(7, 7, 0x3405);
        Assert.Equal(first, map.TryReadGrid(out _)!.Revision);

        // Tilesets whose isSecondary flags disagree are not a primary and a secondary: the offsets are refused
        Guest.U32(Layout + 0x14, Primary);
        Guest.U8(Primary + 1, 0);
        Assert.Null(map.TryReadGrid(out string? reason));
        Assert.Contains("isSecondary", reason);
    }

    [Fact]
    public void TheGridIsRefusedWhenThePinnedOffsetsDoNotDescribeTheGame()
    {
        var map = _game.Presentation.Map;
        Assert.Null(map.TryReadGrid(out string? reason));
        Assert.Contains("NULL", reason);

        LoadEmeraldMap();
        Guest.U32(BackupMapLayout, 17);
        Assert.Null(map.TryReadGrid(out reason));
        Assert.Contains("plus the band", reason);

        Guest.U32(BackupMapLayout, 18);
        Guest.U32(BackupMapLayout + 8, BackupMapData + 2);
        Assert.Null(map.TryReadGrid(out reason));
        Assert.Contains("sBackupMapData", reason);

        Guest.U32(SaveBlock1Ptr, 0);
        Assert.Null(map.TryReadGrid(out reason));
        Assert.Contains("gSaveBlock1Ptr", reason);
        Assert.StartsWith("pinned to include/global.fieldmap.h", _game.Presentation.LayoutSources["BackupMapLayout"]);
        Assert.StartsWith("descriptor (struct MapLayout", _game.Presentation.LayoutSources["MapLayout"]);   // build 46 measures it
    }

    [Fact]
    public void FrlgLayoutsUseWideAttributesAndTheirOwnBorder()
    {
        LoadEmeraldMap();
        WriteLayout(Layout, 3, 2, Cells, frlg: true, borderWidth: 3, borderHeight: 2);
        for (int i = 0; i < 6; i++)
            Guest.U16(Border + (uint)(i * 2), (ushort)(0x20 + i));
        Guest.U32(PrimaryAttributes + 5 * 4, (2u << 29) | (5u << 24) | (7u << 9) | 0x123);
        var grid = _game.Presentation.Map.TryReadGrid(out string? reason);
        Assert.Null(reason);
        Assert.True(grid!.Tilesets.IsFrlg);
        Assert.Equal(640, grid.Tilesets.PrimaryCount);
        Assert.Equal(new MetatileAttributes((2u << 29) | (5u << 24) | (7u << 9) | 0x123, 0x123, 2, 7, 5), grid.AttributesAt(7, 7));

        // GetBorderBlockAt's FRLG branch: ((x - 7 + 8w) % w, (y - 7 + 8h) % h)
        Assert.Equal(0x24 | 0x0C00, grid.BlockAt(-1, 0));
        Assert.Equal(3 * 2, grid.Border.Length);

        WriteLayout(Layout, 3, 2, Cells, frlg: true, borderWidth: 0, borderHeight: 2);
        Assert.Null(_game.Presentation.Map.TryReadGrid(out reason));
        Assert.Contains("border", reason);
    }

    [Fact]
    public void ConnectionsAndConnectedMapsAreReadFromTheHeaders()
    {
        LoadEmeraldMap();
        var map = _game.Presentation.Map;
        Assert.Empty(map.TryReadConnections(out string? reason)!);
        Assert.Null(reason);

        // gMapHeader.connections → MapConnections { count, connections }; MapConnection { direction, offset, mapId (32 bits) }
        Guest.U32(MapHeader + Offset("MapHeader", "connections"), Connections);
        Guest.U32(Connections, 1);
        Guest.U32(Connections + 4, Connections + 0x10);
        Guest.U8(Connections + 0x10, FieldConnection.North);
        Guest.U32(Connections + 0x14, unchecked((uint)-3));
        Guest.U32(Connections + 0x18, new MapId(0, 17).Value);
        var connection = Assert.Single(map.TryReadConnections(out reason)!);
        Assert.Equal(new FieldConnection(FieldConnection.North, -3, new MapId(0, 17)), connection);
        Assert.True(connection.IsEdge);
        Assert.StartsWith("pinned to recipe 37 patch 0026", _game.Presentation.LayoutSources["MapConnection"]);   // the 32-bit mapId form

        // gMapGroups[0][17] → the neighbour's header → its layout
        Guest.U32(MapGroups, MapGroups + 0x100);
        Guest.U32(MapGroups + 0x100 + 17 * 4, NeighbourHeader);
        Guest.U32(NeighbourHeader, NeighbourLayout);
        WriteLayout(NeighbourLayout, 2, 2, NeighbourCells);
        for (int i = 0; i < 4; i++)
            Guest.U16(NeighbourCells + (uint)(i * 2), (ushort)(i + 1));
        var chunk = map.TryReadChunk(connection.Map, out reason);
        Assert.Null(reason);
        Assert.Equal((new MapId(0, 17), NeighbourHeader, NeighbourLayout, 2, 2), (chunk!.Map, chunk.Header, chunk.Layout, chunk.Width, chunk.Height));
        Assert.Equal(new ushort[] { 1, 2, 3, 4 }, chunk.Cells.ToArray());
        Assert.Equal(Primary, chunk.Tilesets.Primary);

        Assert.Null(map.TryReadChunk(new MapId(MapId.FirstAdded), out reason));
        Assert.Contains("added at run time", reason);
        Assert.Null(map.TryReadChunk(new MapId(0, 18), out reason));

        Guest.U8(Connections + 0x10, 9);
        Assert.Null(map.TryReadConnections(out reason));
        Assert.Contains("not a CONNECTION_ value", reason);
        Guest.U32(Connections, 1000);
        Assert.Null(map.TryReadConnections(out reason));
    }

    private void SetCamera()
    {
        Guest.S16(SaveBlock1, 10);                         // pos
        Guest.S16(SaveBlock1 + 2, 20);
        Guest.Bytes(CameraOffset, [4, 0, 2, 4, 1]);        // xPixelOffset, yPixelOffset, xTileOffset, yTileOffset, copyBGToVRAM
        Guest.U32(FieldCamera + 4, 3);                     // spriteId
        Guest.U32(FieldCamera + 8, 1);                     // movementSpeedX
        Guest.U32(FieldCamera + 0x10, 4);                  // x
        Guest.U16(TotalCameraX, 0x1234);
        Guest.U16(TotalCameraX + 2, 0x0567);
        Guest.S16(SpriteCoordX, -3);
        Guest.S16(SpriteCoordX + 2, 2);
    }

    [Fact]
    public void TheCameraPlacesTheScreenOnTheGrid()
    {
        SetCamera();
        var camera = _game.Presentation.Camera.TryRead(out string? reason);
        Assert.Null(reason);
        Assert.NotNull(camera);
        Assert.Equal((10, 20, 4, 0, 2, 4), (camera.PosX, camera.PosY, camera.XPixelOffset, camera.YPixelOffset, camera.XTileOffset, camera.YTileOffset));
        Assert.Equal((0x1234, 0x0567, -3, 2), (camera.TotalPixelOffsetX, camera.TotalPixelOffsetY, camera.SpriteCoordOffsetX, camera.SpriteCoordOffsetY));
        Assert.Null(camera.FollowedSpriteId);   // no callback: the camera follows nothing
        Assert.Equal((1, 0, 4, 0), (camera.MovementSpeedX, camera.MovementSpeedY, camera.CameraX, camera.CameraY));

        // HOFS 4: ring tile 0 is 2 tiles before xTileOffset, so the screen starts a metatile before pos.x, 4 pixels in.
        // VOFS 0 + 8: ring tile 1 is 3 tiles before yTileOffset.
        Assert.Equal((4, 8), (camera.BgHorizontalOffset, camera.BgVerticalOffset));
        Assert.Equal(8 * (2 * 10 - 2) + 4, camera.ViewLeft);
        Assert.Equal(8 * (2 * 20 - 3), camera.ViewTop);

        // With nothing scrolled the screen's top-left is pos itself, 8 pixels down (FieldUpdateBgTilemapScroll's + 8)
        Guest.Bytes(CameraOffset, [0, 0, 0, 0]);
        camera = _game.Presentation.Camera.TryRead(out _)!;
        Assert.Equal((160, 328), (camera.ViewLeft, camera.ViewTop));
        Guest.S16(HorizontalPan, 8);
        Assert.Equal(168, _game.Presentation.Camera.TryRead(out _)!.ViewLeft);

        Guest.U8(CameraOffset + 2, 32);
        Assert.Null(_game.Presentation.Camera.TryRead(out reason));
        Assert.Contains("32-tile ring", reason);
        Guest.U8(CameraOffset + 2, 0);
        Guest.U32(FieldCamera, 0x08ABCDE1);
        Assert.Null(_game.Presentation.Camera.TryRead(out reason));
        Assert.Contains("not a function the build names", reason);
    }

    [Fact]
    public void ActorsCarryTheirCellsSpritesAndAnimationFrames()
    {
        SetCamera();
        uint player = ObjectEvents;
        Put("ObjectEvent", "active", player, 1);
        Put("ObjectEvent", "isPlayer", player, 1);
        Put("ObjectEvent", "singleMovementActive", player, 1);
        Put("ObjectEvent", "graphicsId", player, 0x0100);
        Put("ObjectEvent", "mapId", player, new MapId(0, 16).Value);
        Put("ObjectEvent", "currentElevation", player, 3);
        Put("ObjectEvent", "previousElevation", player, 3);
        Guest.S16(player + Offset("ObjectEvent", "currentCoords"), 12);
        Guest.S16(player + Offset("ObjectEvent", "currentCoords") + 2, 27);
        Guest.S16(player + Offset("ObjectEvent", "previousCoords"), 12);
        Guest.S16(player + Offset("ObjectEvent", "previousCoords") + 2, 28);
        Put("ObjectEvent", "facingDirection", player, 2);
        Put("ObjectEvent", "movementDirection", player, 2);
        Put("ObjectEvent", "movementActionId", player, 0x15);
        Put("ObjectEvent", "spriteId", player, 3);

        // gSprites[3]: x + x2 + gSpriteCoordOffsetX, anims[1][2] a frame command showing image 7 for 5 frames
        uint sprite = Sprites + (uint)(3 * FakeGame.Layout.Struct("Sprite").Size);
        Put("Sprite", "inUse", sprite, 1);
        Put("Sprite", "coordOffsetEnabled", sprite, 1);
        Put("Sprite", "x", sprite, 120);
        Put("Sprite", "y", sprite, 72);
        Put("Sprite", "y2", sprite, unchecked((uint)-4));
        Put("Sprite", "anims", sprite, Anims);
        Put("Sprite", "animNum", sprite, 1);
        Put("Sprite", "animCmdIndex", sprite, 2);
        Guest.U32(Anims + 4, Anims + 0x40);
        Guest.U32(Anims + 0x40 + 2 * 4, 7 | (5u << 16));
        uint other = Sprites + (uint)(5 * FakeGame.Layout.Struct("Sprite").Size);
        Put("Sprite", "inUse", other, 1);

        var camera = _game.Presentation.Camera.TryRead(out _)!;
        var actor = Assert.Single(_game.Presentation.Actors.Read(camera));
        Assert.Equal((0, true, new MapId(0, 16), 0x0100), (actor.Slot, actor.IsPlayer, actor.Map, actor.GraphicsId));
        Assert.Equal((12, 27, 12, 28, true), (actor.TileX, actor.TileY, actor.PreviousTileX, actor.PreviousTileY, actor.IsMoving));
        Assert.Equal((3, 3, 2, 2, 0x15, true), (actor.Elevation, actor.PreviousElevation, actor.FacingDirection, actor.MovementDirection, actor.MovementActionId, actor.SingleMovementActive));
        var drawn = actor.Sprite!;
        Assert.Equal((3, true, 117, 70, 1, 2), (drawn.SpriteId, drawn.InUse, drawn.ScreenX, drawn.ScreenY, drawn.AnimNum, drawn.AnimCmdIndex));
        Assert.Equal(7, drawn.ImageFrame);
        Assert.Equal((camera.ViewLeft + 117, camera.ViewTop + 70), (actor.GridPixelX!.Value, actor.GridPixelY!.Value));
        Assert.Equal(new[] { 5 }, _game.Presentation.Actors.OtherSprites());

        // An END command is no frame; without a camera there is no grid position
        Guest.U32(Anims + 0x40 + 2 * 4, 0xFFFF);
        actor = Assert.Single(_game.Presentation.Actors.Read(null));
        Assert.Null(actor.Sprite!.ImageFrame);
        Assert.Equal(120, actor.Sprite.ScreenX);
        Assert.Null(actor.GridPixelX);

        Guest.U8(PlayerAvatar + 5, 0);
        Assert.Equal(0, _game.Presentation.Actors.Player.ObjectEventSlot);
    }

    [Fact]
    public void TransitionsReportFadesTasksWindowsAndTheUi()
    {
        Assert.True(FakeGame.Game.Binding.TryGetFunctionAddress("Probe", out uint probe));
        Guest.U32(Main + 4, FakeGame.CB2OverworldAddress | 1);
        // PaletteFadeControl word 3: y 15-19, targetY 20-24, active 31; word 4: blendColor 0-14, yDec 15, mode 17-18
        Guest.U32(PaletteFade + 0x0C, (8u << 15) | (16u << 20) | (1u << 31));
        Guest.U32(PaletteFade + 0x10, 0x7FFF);
        Guest.U32(Tasks, probe | 1);
        Guest.U8(Tasks + 4, 1);
        Guest.U32(Tasks + 64 * 3, 0x08ABCDE1);               // struct Task is 64 bytes in build 46
        Guest.U8(Tasks + 64 * 3 + 4, 1);
        Guest.U32(Tasks + 64 * 4, probe | 1);                 // inactive
        for (int i = 0; i < 32; i++)
            Guest.U8(Windows + (uint)(i * 12), 0xFF);
        Guest.Bytes(Windows, [0, 2, 15, 27, 4, 15]);           // the standard message box (src/menu.c:80-90)
        Guest.Bytes(Windows + 12, [0, 22, 1, 7, 10, 15]);      // the start menu (src/menu.c:396)
        Guest.Bytes(MessageBoxMode, [2, 1, 0xFF]);
        Put("SaveBlock1", "flashLevel", SaveBlock1, 3);

        var state = _game.Presentation.Transitions.Read();
        Assert.Empty(state.Issues);
        Assert.Equal(("CB2_Overworld", false), (state.Callback2, state.InBattle));
        Assert.True(state.IsOverworldCallback);
        Assert.Equal(new FieldPaletteFade(true, 8, 16, 0x7FFF, 0, false), state.Fade);
        Assert.False(state.Fade!.IsOpaque);
        Assert.Equal(new[] { "Probe", "0x08ABCDE1" }, state.ActiveTasks);
        Assert.Equal(new[] { new FieldWindow(0, 0, 2, 15, 27, 4, 15), new FieldWindow(1, 0, 22, 1, 7, 10, 15) }, state.Windows);
        Assert.Equal(2, state.Bg0Windows.Count());
        Assert.True(state.IsMessageBoxShown);
        Assert.True(state.IsStartMenuShown);
        Assert.True(state.IsMenuShown);
        Assert.False(state.IsMapNamePopupShown);
        Assert.Equal(3, state.FlashLevel);

        // Values the pinned offsets cannot hold are reported, not trusted
        Guest.U32(PaletteFade + 0x0C, 20u << 15);
        Guest.U8(Tasks + 4, 2);
        Guest.U8(Windows, 7);
        state = _game.Presentation.Transitions.Read();
        Assert.Null(state.Fade);
        Assert.Empty(state.ActiveTasks);
        Assert.Empty(state.Windows);
        Assert.Equal(3, state.Issues.Count);
    }

    [Fact]
    public void TransitionClassesFollowTheGamesTaskAndCallbackNames()
    {
        static FieldTransitionState State(string? callback2, params string[] tasks) =>
            new(null, callback2, false, null, tasks, [], 0, 0xFF, 0xFF, 0, []);

        Assert.True(State("CB2_Overworld", "Task_DoDoorWarp").IsWarping);
        Assert.True(State("CB2_Overworld", "Task_ExitDoor").IsArriving);
        Assert.True(State("CB2_Overworld", "Task_AnimateDoor").IsDoorAnimating);
        Assert.True(State("CB2_Overworld", "Task_BattleTransition").IsEnteringBattle);
        Assert.True(State("CB2_Overworld", "Task_HandleYesNoInput").IsMenuShown);
        Assert.True(State("CB2_Overworld", "Task_MapNamePopUpWindow").IsMapNamePopupShown);
        Assert.True(State("CB2_LoadMap").IsLoadingMap);
        var idle = State("CB2_Overworld");
        Assert.False(idle.IsWarping || idle.IsArriving || idle.IsDoorAnimating || idle.IsEnteringBattle || idle.IsMenuShown || idle.IsLoadingMap || idle.IsMessageBoxShown);
        Assert.True(new FieldPaletteFade(false, 16, 16, 0, 0, false).IsOpaque);
    }

    // The field at rest on Route 101's map cell (0, 0): the player stands there, the camera at its default pan (SetCameraPanning:
    // vertical + 32, src/field_camera.c:497-508), and a 2×2 Route 102 connected to the north at offset 1
    private static void LoadField()
    {
        LoadEmeraldMap();
        Guest.U32(Main + 4, FakeGame.CB2OverworldAddress | 1);
        for (int i = 0; i < 32; i++)
            Guest.U8(Windows + (uint)(i * 12), 0xFF);
        Guest.Bytes(MessageBoxMode, [0, 0xFF, 0xFF]);
        Guest.U16(PrimaryAttributes + 5 * 2, 0x1002);       // MB_TALL_GRASS, covered
        Guest.U16(SecondaryMetatiles + 1 * 16 + 4 * 2, 9);  // a top-half tile: split metatile 513 covers actors

        Guest.S16(HorizontalPan + 2, 32);                   // sVerticalCameraPan

        Guest.U32(MapHeader + Offset("MapHeader", "connections"), Connections);
        Guest.U32(Connections, 1);
        Guest.U32(Connections + 4, Connections + 0x10);
        Guest.U8(Connections + 0x10, FieldConnection.North);
        Guest.U32(Connections + 0x14, 1);
        Guest.U32(Connections + 0x18, new MapId(0, 17).Value);
        Guest.U32(MapGroups, MapGroups + 0x100);
        Guest.U32(MapGroups + 0x100 + 17 * 4, NeighbourHeader);
        Guest.U32(NeighbourHeader, NeighbourLayout);
        WriteLayout(NeighbourLayout, 2, 2, NeighbourCells);
        WriteLayout(Layout, 3, 2, Cells);
        for (int i = 0; i < 4; i++)
            Guest.U16(NeighbourCells + (uint)(i * 2), 0x0C06);   // metatile 6 (MB_NORMAL), impassable

        // The player at grid (7, 7): SetSpritePosToMapCoords puts its 16×32 sprite at x = 7 * 16 + 8, y = 7 * 16 + 16 - 16
        uint player = ObjectEvents;
        Put("ObjectEvent", "active", player, 1);
        Put("ObjectEvent", "isPlayer", player, 1);
        Put("ObjectEvent", "mapId", player, new MapId(0, 16).Value);
        Put("ObjectEvent", "currentElevation", player, 3);
        Guest.S16(player + Offset("ObjectEvent", "currentCoords"), 7);
        Guest.S16(player + Offset("ObjectEvent", "currentCoords") + 2, 7);
        Guest.S16(player + Offset("ObjectEvent", "previousCoords"), 7);
        Guest.S16(player + Offset("ObjectEvent", "previousCoords") + 2, 7);
        Put("ObjectEvent", "facingDirection", player, 4);
        Put("ObjectEvent", "spriteId", player, 1);
        uint sprite = Sprites + (uint)FakeGame.Layout.Struct("Sprite").Size;
        Put("Sprite", "inUse", sprite, 1);
        Put("Sprite", "coordOffsetEnabled", sprite, 1);
        Put("Sprite", "x", sprite, 120);
        Put("Sprite", "y", sprite, 112);
        Put("Sprite", "centerToCornerVecY", sprite, unchecked((uint)-16));
        // gSpriteCoordOffsetY = gTotalCameraPixelOffsetY - sVerticalCameraPan - 8 (src/field_camera.c:517)
        Guest.S16(SpriteCoordX + 2, -40);

        // An NPC, local id 3, and an invisible one, which is left out
        uint npc = ObjectEvents + (uint)FakeGame.Layout.Struct("ObjectEvent").Size;
        Put("ObjectEvent", "active", npc, 1);
        Put("ObjectEvent", "mapId", npc, new MapId(0, 16).Value);
        Put("ObjectEvent", "localId", npc, 3);
        Put("ObjectEvent", "movementType", npc, 2);
        Put("ObjectEvent", "facingDirection", npc, 1);
        Put("ObjectEvent", "spriteId", npc, 40);
        Guest.S16(npc + Offset("ObjectEvent", "currentCoords"), 9);
        Guest.S16(npc + Offset("ObjectEvent", "currentCoords") + 2, 8);
        Guest.S16(npc + Offset("ObjectEvent", "previousCoords"), 9);
        Guest.S16(npc + Offset("ObjectEvent", "previousCoords") + 2, 8);
        uint hidden = npc + (uint)FakeGame.Layout.Struct("ObjectEvent").Size;
        Put("ObjectEvent", "active", hidden, 1);
        Put("ObjectEvent", "invisible", hidden, 1);
        Put("ObjectEvent", "spriteId", hidden, 41);
    }

    [Fact]
    public void TheOverworldIsAWorldInMapCells()
    {
        LoadField();
        var source = _game.CreateScenePresentation();
        var sample = source.Sample(100);
        Assert.Equal("", sample.Reason);
        Assert.True(sample.IsPresentableWorld);
        Assert.Equal((100L, EmeraldScenePresentation.Overworld), (sample.Frame, sample.ContentKind));
        Assert.Equal(NativeLayers.Bg0, sample.Interface);
        Assert.Equal(SceneTransition.None, sample.Transition);

        var world = sample.World!;
        Assert.Equal((ModKey.Parse("game:map/route101"), 16), (world.Id, world.CellPixels));
        var main = world.Chunks[0];
        Assert.Equal((world.Id, -7, -7, 18, 16), (main.Key, main.OriginX, main.OriginY, main.Width, main.Height));

        // Map cell (0, 0) is chunk cell (7, 7): tall grass at elevation 3, blocked; map cell (1, 0) secondary 513, deep water, overhead
        Assert.Equal(new WorldCell(SurfaceClass.TallGrass, 3, CellFlags.Blocked, 5), main[7, 7]);
        Assert.Equal(new WorldCell(SurfaceClass.Water, 4, CellFlags.Overhead, 513), main[8, 7]);
        Assert.True(main[0, 0].Flags.HasFlag(CellFlags.Border));
        Assert.Equal(CellFlags.Border | CellFlags.Blocked, main[0, 0].Flags);

        // Route 102 to the north at offset 1: its 2×2 layout ends at scene row 0; MB_NORMAL with collision is a wall
        var north = Assert.Single(world.Chunks.Skip(1));
        Assert.Equal((ModKey.Parse("game:map/route102"), 1, -2, 2, 2), (north.Key, north.OriginX, north.OriginY, north.Width, north.Height));
        Assert.Equal(new WorldCell(SurfaceClass.Wall, 0, CellFlags.Blocked, 6), north[0, 0]);

        // The player stands centred on map cell (0, 0), and so does the view
        var player = sample.Actors[0];
        Assert.Equal((EmeraldScenePresentation.PlayerKey, 0, ActorRole.Player), (player.Id, player.Instance, player.Role));
        Assert.Equal((0.5f, 0.5f, 3f, Facing.Right, false, "idle", true), (player.X, player.Y, player.Height, player.Facing, player.Moving, player.Animation, player.Visible));
        Assert.Equal(new SceneCamera(0.5f, 0.5f, 15, 10, EmeraldScenePresentation.PlayerKey), sample.Camera);
        var npc = Assert.Single(sample.Actors.Skip(1));
        Assert.Equal((ModKey.Parse("game:npc/route101.3"), 1, ActorRole.Character, 2.5f, 1.5f, Facing.Down), (npc.Id, npc.Instance, npc.Role, npc.X, npc.Y, npc.Facing));
    }

    [Fact]
    public void AnUnchangedFrameReusesTheWorldAndAMapChangeMakesANewRevision()
    {
        LoadField();
        var source = _game.CreateScenePresentation();
        var first = source.Sample(1).World!;
        Assert.Same(first, source.Sample(2).World);
        Assert.Equal(1, source.WorldBuilds);

        // A door opens: MapGridSetMetatileIdAt swaps map cell (0, 0)'s metatile
        Cell(7, 7, 0x3006);
        var opened = source.Sample(3).World!;
        Assert.NotSame(first, opened);
        Assert.Equal(first.Id, opened.Id);
        Assert.NotEqual(first.Revision, opened.Revision);
        Assert.NotEqual(first.Chunks[0].Revision, opened.Chunks[0].Revision);
        Assert.Same(first.Chunks[1].Cells, opened.Chunks[1].Cells);   // the neighbour is reused, not rebuilt
        Assert.Same(opened, source.Sample(4).World);
        Assert.Equal(2, source.WorldBuilds);

        // Closing it again is the first grid again
        Cell(7, 7, 0x3405);
        Assert.Equal(first.Revision, source.Sample(5).World!.Revision);

        // Walking over the edge loads the next map without a warp: a connection
        Put("WarpData", "mapId", SaveBlock1 + Offset("SaveBlock1", "location"), new MapId(0, 17).Value);
        var stepped = source.Sample(6);
        Assert.Equal(ModKey.Parse("game:map/route102"), stepped.World!.Id);
        Assert.Equal(TransitionKind.Connection, stepped.Transition.Kind);
        Assert.Equal(TransitionKind.None, source.Sample(7).Transition.Kind);
    }

    [Fact]
    public void ElevationZeroAndFifteenTakeTheNearestGroundHeight()
    {
        // 5×3: ground 3 on the left, raised 4 on the right, a wall column (0) between, a bridge (15) in the 3s
        byte[] elevations =
        [
            3, 3, 0, 4, 4,
            3, 15, 0, 4, 4,
            3, 0, 0, 4, 4,
        ];
        Assert.Equal(new byte[]
        {
            3, 3, 3, 4, 4,   // (2, 0) touches a 3 and a 4: a tie, the lower
            3, 3, 4, 4, 4,   // the bridge cell takes its ground; (2, 1) touches only a 4 in the first step
            3, 3, 4, 4, 4,   // (1, 2) touches 3s, (2, 2) only a 4
        }, GroundHeights.Resolve(elevations, 5, 3));

        // A true step stays a step; no height at all is 0
        Assert.Equal(new byte[] { 1, 3, 4 }, GroundHeights.Resolve([1, 3, 4], 3, 1));
        Assert.Equal(new byte[] { 0, 0 }, GroundHeights.Resolve([0, 15], 2, 1));

        // The most common height at the nearest distance beats a lower one: the centre touches 4, 4 and 3
        Assert.Equal(4, GroundHeights.Resolve([0, 4, 0, 4, 0, 3, 0, 0, 0], 3, 3)[4]);
        // Nearer beats more common: (0, 0) is one step from a 3 and two from three 4s
        Assert.Equal(3, GroundHeights.Resolve([0, 3, 0, 0, 4, 4, 0, 4, 0], 3, 3)[0]);
    }

    [Fact]
    public void CellsAndActorsCarryGroundHeights()
    {
        LoadField();
        var source = _game.CreateScenePresentation();
        var main = source.Sample(1).World!.Chunks[0];
        // Every band cell is undefined (elevation 0): (0, 0) is nearest map cell (0, 0) at height 3, the right side nearest (1, 0) at 4
        Assert.Equal((3, 3), (main[0, 0].Height, main[7, 7].Height));
        Assert.Equal((4, 4), (main[8, 7].Height, main[17, 7].Height));

        // The player on a door (elevation 0) stands on the ground under it, not in a pit
        Put("ObjectEvent", "currentElevation", ObjectEvents, 0);
        Assert.Equal(3f, source.Sample(2).Actors[0].Height);
    }

    [Fact]
    public void TheLoadedLayoutsChunksAreTexturedFromItsMetatileAtlas()
    {
        LoadField();
        // Tile 1: every pixel colour 1 of palette 0 (red); tile 5, the top half's first tile, empty
        Memory.VRAM.AsSpan(1 * 32, 32).Fill(0x11);
        Guest.U16(PlttBufferUnfaded, 0x7C00);          // backdrop: blue
        Guest.U16(PlttBufferUnfaded + 2, 0x001F);      // palette 0 colour 1: red
        var source = _game.CreateScenePresentation();
        var world = source.Sample(1).World!;
        var key = Assert.IsType<ModKey>(world.Chunks[0].Tileset);
        Assert.Equal(key, world.Chunks[1].Tileset);   // Route 102 uses the same tileset pair
        Assert.StartsWith("game:tileset/", key.ToString());

        var image = source.TryGetImage(key)!;
        Assert.Equal((512, 512, 16, ResourceScope.World), (image.Width, image.Height, image.TileSize, image.Scope));
        // Metatile 5 at column 5, row 0: its top-left quadrant is tile 1 (red); tiles 2-8 are empty, so the backdrop shows
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(image, 5 * 16 + 3, 3));
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(image, 5 * 16 + 12, 12));
        Assert.Same(image.Rgba, source.TryGetImage(key)!.Rgba);   // composed once
        Assert.Null(source.TryGetImage(ModKey.Parse("game:tileset/0000000000000000")));

        // The same tilesets and palettes in another source give the same key: it names the content, not an address
        Assert.Equal(key, _game.CreateScenePresentation().Sample(2).World!.Chunks[0].Tileset);

        // A palette change is a new atlas and a new world; the previous atlas stays available while it may be held
        Guest.U16(PlttBufferUnfaded + 2, 0x03E0);
        var recoloured = source.Sample(3).World!;
        Assert.NotEqual(world.Revision, recoloured.Revision);
        var greenKey = recoloured.Chunks[0].Tileset!.Value;
        Assert.NotEqual(key, greenKey);
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Pixel(source.TryGetImage(greenKey)!, 5 * 16, 0));
        Assert.NotNull(source.TryGetImage(key));
    }

    private static byte[] Pixel(PresentationImage image, int x, int y) => image.Rgba.AsSpan((y * image.Width + x) * 4, 4).ToArray();

    [Fact]
    public void FadesBattlesScreensAndUnreadableFramesAreReportedNotHidden()
    {
        LoadField();
        var source = _game.CreateScenePresentation();

        // Boot, before the game names a main callback: pending, and no transition yet
        Guest.U32(Main + 4, 0);
        Assert.Equal((SceneReadiness.Pending, TransitionKind.None), (source.Sample(0).Readiness, source.Sample(0).Transition.Kind));
        Guest.U32(Main + 4, FakeGame.CB2OverworldAddress | 1);

        // A fade to black, half way: the world is still ready, with the game's fade
        Guest.U32(PaletteFade + 0x0C, (8u << 15) | (16u << 20) | (1u << 31));
        var faded = source.Sample(1);
        Assert.True(faded.IsPresentableWorld);
        Assert.Equal(new SceneTransition(TransitionKind.Fade, 0.5f, 0), faded.Transition);
        Guest.U32(PaletteFade + 0x10, 0x7FFF);
        Assert.Equal(0xFFFFFFu, source.Sample(2).Transition.FadeColor);
        Guest.U32(PaletteFade + 0x10, 3u << 17);   // mode TIME_OF_DAY_FADE, black: BeginTimeOfDayPaletteFade on a map with natural light
        Assert.Equal(new SceneTransition(TransitionKind.Fade, 0.5f, 0), source.Sample(2).Transition);
        Guest.U32(PaletteFade + 0x0C, 0);

        // gMain.inBattle (bit 1 of the byte at 0x439): the game's own picture
        Guest.U8(Main + 0x439, 0x02);
        var battle = source.Sample(3);
        Assert.Equal((SceneContent.Native, EmeraldScenePresentation.Battle, NativeLayers.All), (battle.Content, battle.ContentKind, battle.Interface));
        Assert.Equal(TransitionKind.Leaving, battle.Transition.Kind);
        Guest.U8(Main + 0x439, 0);

        // Another main callback is a full-screen screen of the game's own
        Assert.True(FakeGame.Game.Binding.TryGetFunctionAddress("Probe", out uint probe));
        Guest.U32(Main + 4, probe | 1);
        var screen = source.Sample(4);
        Assert.Equal((SceneContent.Native, EmeraldScenePresentation.Screen), (screen.Content, screen.ContentKind));

        // An unnamed main callback cannot be told apart: pending, not native
        Guest.U32(Main + 4, 0x08123457);
        var unknown = source.Sample(5);
        Assert.Equal((SceneContent.Unknown, SceneReadiness.Pending), (unknown.Content, unknown.Readiness));
        Assert.Equal(TransitionKind.Returning, unknown.Transition.Kind);

        // Back in the field after another screen, fading in: returning
        Guest.U32(Main + 4, FakeGame.CB2OverworldAddress | 1);
        Guest.U32(PaletteFade + 0x0C, (4u << 15) | (1u << 31));
        Assert.Equal(TransitionKind.Returning, source.Sample(6).Transition.Kind);
        Guest.U32(PaletteFade + 0x0C, 0);
        Assert.Equal(TransitionKind.None, source.Sample(7).Transition.Kind);

        // The field with a grid the pinned offsets do not describe: failed, with the reason
        Guest.U32(BackupMapLayout, 17);
        var failed = source.Sample(8);
        Assert.Equal(SceneReadiness.Failed, failed.Readiness);
        Assert.Contains("plus the band", failed.Reason);
        Assert.False(failed.IsPresentableWorld);
    }
}
