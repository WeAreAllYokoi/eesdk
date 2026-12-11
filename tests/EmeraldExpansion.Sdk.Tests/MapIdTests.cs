using ADMG101.Modding.Descriptors;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class MapIdTests
{
    private const string Build46 = Target.GameId;

    [Fact]
    public void ABaseMapKeepsItsSourceValueGroupAndNumber()
    {
        var route101 = new MapId(0, 16);
        Assert.Equal(16u, route101.Value);
        Assert.False(route101.IsAdded);
        Assert.Equal((0, 16), (route101.Group, route101.Num));
        Assert.Equal(new MapId(0xFF, 0xFF), MapId.FromValue(0xFFFF));
        Assert.Equal("map 0.16", route101.ToString());
    }

    [Fact]
    public void AnAddedMapIsOne32BitValueWithNoGroupOrNumber()
    {
        var added = new MapId(MapId.FirstAdded + 0x1234);
        Assert.True(added.IsAdded);
        Assert.Equal(0x11234u, added.Value);
        Assert.Throws<InvalidOperationException>(() => added.Group);
        Assert.Throws<InvalidOperationException>(() => added.Num);
        Assert.Equal("map 0x11234", added.ToString());
        Assert.True(new MapId(uint.MaxValue).IsAdded);
        Assert.Equal(uint.MaxValue, MapId.FromValue(-1).Value);
    }

    [Theory]
    [InlineData(256, 0)]
    [InlineData(0, 256)]
    [InlineData(-1, 0)]
    public void ABaseMapsGroupAndNumberAreBytes(int group, int num)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapId(group, num));
    }

    [Fact]
    public void Build46CarriesOne32BitMapIdInEveryMapMember()
    {
        var layout = ApiDescriptors.Load(Build46);
        foreach (string owner in new[] { "WarpData", "ObjectEvent", "WildPokemonHeader" })
        {
            var layoutOfStruct = layout.Struct(owner);
            Assert.True(layoutOfStruct.TryGetField("mapId", out var mapId), $"{owner} has no mapId");
            Assert.Equal(4, mapId!.Size);
            Assert.False(layoutOfStruct.TryGetField("mapGroup", out _), $"{owner} still has a map group");
            Assert.False(layoutOfStruct.TryGetField("mapNum", out _), $"{owner} still has a map number");
        }
        Assert.True(layout.Struct("MapHeader").TryGetField("mapLayoutId", out var layoutId));
        Assert.Equal(4, layoutId!.Size);
    }
}
