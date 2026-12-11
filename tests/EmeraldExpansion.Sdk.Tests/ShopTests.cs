using System.Buffers.Binary;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Shops without a running game: the <c>pokemart</c> bytes and list layout the builder writes (event.inc:
/// <c>.byte SCR_OP_POKEMART</c>, <c>.4byte products</c>; lists <c>.align 2</c>, one <c>.4byte</c> ID each, <c>.4byte ITEM_NONE</c>),
/// full-width IDs, refusals, the request states and criterion composition. The native shop itself is covered by the
/// native acceptance selector <c>shops/dynamic-shop</c>.
/// </summary>
public sealed class ShopTests
{
    private const string GameId = Target.GameId;
    private static readonly ScriptNative Closed = new("shop-test", "shops:closed", 0x90000011);
    private static readonly Lazy<ScriptEncoding> Encoding = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));

    [Fact]
    public void PokemartPointsAtAWordAlignedFullWidthListEndingInItemNone()
    {
        var encoding = Encoding.Value;
        var added = ContentRef.Added(ContentKey.Parse("shop-test:glimmer-ball"));
        var program = new ScriptBuilder(encoding, "shop-test")
            .LockAll()
            .Pokemart([ContentRef.Base("ITEM_POTION"), added, ContentRef.Of(4)])
            .CallNative(Closed)
            .ReleaseAll()
            .End()
            .Build();
        Assert.Equal([ContentRef.Base("ITEM_POTION"), added, ContentRef.Of(4)], program.Items);

        const uint address = 0x02100000;
        uint potion = (uint)encoding.Layout.Ids.Items["ITEM_POTION"];
        byte[] bytes = program.Link(address, _ => 0, item => item == added ? 70000u : item.Id ?? potion);

        // lockall, then pokemart and its 4-byte list pointer, as the macro writes them
        Assert.Equal(encoding.Opcode("LOCKALL"), bytes[0]);
        Assert.Equal(encoding.Opcode("POKEMART"), bytes[1]);
        uint list = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(2));
        Assert.Equal(encoding.Opcode("CALLNATIVE"), bytes[6]);
        Assert.Equal(Closed.Address, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(7)));
        Assert.Equal(encoding.Opcode("RELEASEALL"), bytes[11]);
        Assert.Equal(encoding.Opcode("END"), bytes[12]);
        Assert.Equal(13, program.CodeLength);

        // The list follows the code, word aligned, one full-width ID per entry (70000 does not fit 16 bits), then ITEM_NONE
        Assert.Equal(0u, list % 4);
        int at = checked((int)(list - address));
        Assert.True(at >= program.CodeLength);
        uint[] entries = Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 4 * i))).ToArray();
        Assert.Equal([potion, 70000u, 4u, 0u], entries);
        Assert.Equal(at + 16, bytes.Length);
    }

    [Fact]
    public void TwoListsInOneScriptGetTheirOwnEntries()
    {
        var program = new ScriptBuilder(Encoding.Value, "shop-test")
            .Pokemart([ContentRef.Of(1)])
            .Pokemart([ContentRef.Of(2), ContentRef.Of(3)])
            .End()
            .Build();
        byte[] bytes = program.Link(0x02000000, _ => 0, item => item.Id!.Value);
        uint first = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(1)) - 0x02000000;
        uint second = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(6)) - 0x02000000;
        Assert.Equal([1u, 0u], Words(bytes, first, 2));
        Assert.Equal([2u, 3u, 0u], Words(bytes, second, 3));
    }

    [Fact]
    public void ANativeListIsTheListsAddress()
    {
        var program = new ScriptBuilder(Encoding.Value, "shop-test").Pokemart(0x0838D2A0).End().Build();
        byte[] bytes = program.Link(0x02000000, _ => 0);
        Assert.Equal(0x0838D2A0u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(1)));
        Assert.Empty(program.Items);
    }

    [Fact]
    public void RefusesListsTheShopCannotRead()
    {
        var s = new ScriptBuilder(Encoding.Value, "shop-test");
        Assert.Throws<ArgumentException>(() => s.Pokemart(Array.Empty<ContentRef>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Pokemart(0u));
        Assert.Throws<ArgumentException>(() => ShopList.Custom());

        var program = new ScriptBuilder(Encoding.Value, "shop-test").Pokemart([ContentRef.Of(5)]).End().Build();
        // Item IDs are resolved when linked: no resolver, or an item that resolves to ITEM_NONE (which would end the list), fails
        Assert.Throws<InvalidOperationException>(() => program.Link(0x02000000, _ => 0));
        Assert.Throws<InvalidOperationException>(() => program.Link(0x02000000, _ => 0, _ => 0));
    }

    [Fact]
    public void RequestsCancelOnlyWhileQueuedAndRecordTheirEnd()
    {
        var shop = ContentKey.Parse("shop-test:corner");
        var queued = new ShopRequest(shop);
        Assert.Equal(ShopRequestState.Queued, queued.State);
        Assert.True(queued.Cancel());
        Assert.Equal(ShopRequestState.Cancelled, queued.State);
        Assert.False(queued.Start()); // a cancelled request never opens

        var open = new ShopRequest(shop);
        Assert.True(open.Start());
        Assert.Equal(ShopRequestState.Active, open.State);
        Assert.False(open.Cancel()); // an open shop closes only through its own Quit
        open.Finish(ShopRequestState.Completed);
        Assert.Equal(ShopRequestState.Completed, open.State);
        Assert.Null(open.Failure);
    }

    [Fact]
    public void AllStopsAtTheFirstFailingCriterion()
    {
        var asked = new List<string>();
        ShopCriterion Rule(string name, bool result) => (_, _) => { asked.Add(name); return result; };
        Assert.True(ShopProgress.All(Rule("a", true), Rule("b", true))(null!, 13));
        Assert.Equal(["a", "b"], asked);
        asked.Clear();
        Assert.False(ShopProgress.All(Rule("a", false), Rule("b", true))(null!, 13));
        Assert.Equal(["a"], asked);
        Assert.Throws<ArgumentException>(() => ShopProgress.All());
        Assert.Throws<ArgumentException>(() => ShopProgress.All(Rule("a", true), null!));
    }

    [Fact]
    public void TheCriterionSignatureIsTheMeasuredShopCriteriaPrototype()
    {
        // ADMG-101's tests/ADMG101.Modding.Tests/Fixtures/recipe38-callback-fields.json: ItemInfo.shopCriteriaFunc is bool32
        // (*)(enum Item)
        var signature = ADMG101.ModApi.Guest.NativeSignature.Parse(ShopCriteria.Signature);
        Assert.Equal("u32", signature.Result.Code);
        Assert.Equal(["u32"], signature.Parameters.Select(p => p.Code));
    }

    private static uint[] Words(byte[] bytes, uint offset, int count) =>
        [.. Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(checked((int)offset + 4 * i))))];
}
