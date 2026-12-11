using AGBModern;
using EmeraldExpansion.Sdk.Data;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>The generated views read synthetic memory through the registered build's layout.</summary>
public sealed class ViewTests
{
    private const uint ObjectEvents = 0x02000100;
    private const uint SaveBlock1 = 0x02003000;

    [Fact]
    public void ViewsReadFieldsAndBitFieldsInPlace()
    {
        try
        {
            ExpansionSdk.RegisterTarget(Target.RomSha1);
            Array.Clear(Memory.EWRAM, 0, 0x8000);
            uint second = ObjectEvents + 40;                 // build 46: struct ObjectEvent is 40 bytes
            Memory.Poke<byte>(second) = 0x01;                // active
            Memory.Poke<byte>(second + 1) = 0x20;            // invisible
            Memory.Poke<ushort>(second + 4) = 0x1234;        // graphicsId
            Memory.Poke<byte>(second + 0x0B) = 0x53;         // currentElevation 3, previousElevation 5
            Memory.Poke<short>(second + 0x10) = -2;          // currentCoords.x
            Memory.Poke<short>(second + 0x12) = 7;           // currentCoords.y
            Memory.Poke<byte>(second + 0x23) = 9;            // spriteId
            Memory.Poke<uint>(second + 36) = 0x0203;         // mapId: MAP_GROUP 2, MAP_NUM 3

            var view = ObjectEventView.ElementAt(ObjectEvents, 1);
            Assert.Equal(second, view.Address);
            Assert.Equal(40, ObjectEventView.StructSize);
            Assert.Equal(1, view.Active);
            Assert.Equal(1, view.Invisible);
            Assert.Equal(0, view.Frozen);
            Assert.Equal(0x1234, view.GraphicsId);
            Assert.Equal(3, view.CurrentElevation);
            Assert.Equal(5, view.PreviousElevation);
            Assert.Equal(-2, view.CurrentCoords.X);
            Assert.Equal(7, view.CurrentCoords.Y);
            Assert.Equal(9, view.SpriteId);
            Assert.Equal(0x0203u, view.MapId);
            Assert.Equal(0, ObjectEventView.ElementAt(ObjectEvents, 0).Active);

            // Build 46's SaveBlock1: location (WarpData: mapId u32 at 0, x at 6) at 4; flags at 6092
            Memory.Poke<uint>(SaveBlock1 + 4) = 0x1A05;          // location.mapId: MAP_GROUP 0x1A, MAP_NUM 5
            Memory.Poke<short>(SaveBlock1 + 4 + 6) = 5;          // location.x
            Memory.Poke<short>(SaveBlock1 + 0) = 12;             // pos.x
            Memory.Poke<byte>(SaveBlock1 + 6092 + 1) = 0x80;     // flags[1] bit 7: flag 0x0F
            var save = new SaveBlock1View(SaveBlock1);
            Assert.Equal(0x1A05u, save.Location.MapId);
            Assert.Equal(5, save.Location.X);
            Assert.Equal(12, save.Pos.X);
            Assert.Equal(0x80, save.Flags(1));

            uint sprite = 0x02006000;
            Memory.Poke<short>(sprite + 0x2E + 12) = -5;
            Memory.Poke<byte>(sprite + 3) = 0x80;                // oam.size = 2 (bits 6-7 of byte 3)
            var spriteView = new SpriteView(sprite);
            Assert.Equal(-5, spriteView.Data(6));
            Assert.Equal(2, spriteView.Oam.Size);
            Assert.Throws<ArgumentOutOfRangeException>(() => spriteView.Data(8));

            Memory.Poke<byte>(0x03001439) = 0x02;
            Assert.Equal(1, new MainView(0x03001000).InBattle);
            Memory.Poke<byte>(0x03001439) = 0x00;
            Assert.Equal("struct Main at 0x03001000", new MainView(0x03001000).ToString());
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void ViewsRefuseToReadWithoutARegisteredBuild()
    {
        ExpansionSdk.ResetForTests();
        var e = Assert.Throws<NotSupportedException>(() => new ObjectEventView(ObjectEvents).GraphicsId);
        Assert.Contains("No Emerald Expansion build with an API descriptor is registered", e.Message);
        Assert.Throws<NotSupportedException>(() => ObjectEventView.StructSize);
    }

    [Fact]
    public void FieldAccessReadsSignedUnsignedAndBitFields()
    {
        var main = FakeGame.Layout.Struct("Main");
        var inBattle = main.Access("inBattle");
        Memory.Poke<byte>(0x03001439) = 0xFF;
        Assert.Equal(1u, inBattle.ReadUInt(0x03001000));
        Assert.Equal(-1, inBattle.ReadInt(0x03001000));
        Assert.True(inBattle.ReadBool(0x03001000));
        Memory.Poke<byte>(0x03001439) = 0;
        Assert.Equal(0x03001004u, main.Access("callback2").AddressIn(0x03001000));
        Assert.Throws<ArgumentOutOfRangeException>(() => main.Access("callback2").ReadUInt(0));
    }
}
