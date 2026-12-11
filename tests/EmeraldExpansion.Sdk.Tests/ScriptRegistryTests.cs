using System.Buffers.Binary;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using ADMG101.Modding.Persistence;
using System.Text;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp.Mods;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Script composition and the script context a script function sees, over build 46's descriptor: placement
/// order, keys resolved across mods, missing scripts and what refers to them, and the context members a function sets.
/// </summary>
public sealed class ScriptRegistryTests
{
    private const string GameId = Target.GameId;
    private const uint Base = 0x0E000000, Context = 0x02036000;
    private static readonly Lazy<ScriptEncoding> Build46 = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));

    private readonly ScriptEncoding _encoding = Build46.Value;

    // The registry asks the SDK's host which mods loaded
    public ScriptRegistryTests() => SdkTestHost.Bind(TestMods.C, FakeGame.Game.Binding);
    private readonly List<string> _log = [];

    [Fact]
    public void PlacesScriptsInKeyOrderAndLinksThemAcrossMods()
    {
        Assert.True(_encoding.HasTextEncoding);
        var lib = Script("lib-mod", s => s.SetVar("VAR_RESULT", 7).Return());
        var main = Script("main-mod", s => s.Call("lib-mod:shared").Goto("main-mod:after"));
        var after = Script("main-mod", s => s.Call("lib-mod:shared").End());

        // The same scripts in any definition order give the same placement
        var one = Compose(("main-mod:start", main), ("lib-mod:shared", lib), ("main-mod:after", after));
        var two = Compose(("main-mod:after", after), ("main-mod:start", main), ("lib-mod:shared", lib));
        Assert.Equal(one.Composition.Placed.OrderBy(p => p.Key.ToString()), two.Composition.Placed.OrderBy(p => p.Key.ToString()));
        Assert.Equal(one.Memory, two.Memory);

        var placed = one.Composition.Placed;
        Assert.Equal(Base, placed[Key("lib-mod:shared")]);
        Assert.Equal(Base + (uint)lib.Length, placed[Key("main-mod:after")]);
        Assert.Equal(Base + (uint)(lib.Length + after.Length), placed[Key("main-mod:start")]);
        Assert.Empty(one.Composition.Missing);

        // main's call and goto carry the other scripts' addresses
        int start = lib.Length + after.Length;
        Assert.Equal(placed[Key("lib-mod:shared")], BinaryPrimitives.ReadUInt32LittleEndian(one.Memory.AsSpan(start + 1)));
        Assert.Equal(placed[Key("main-mod:after")], BinaryPrimitives.ReadUInt32LittleEndian(one.Memory.AsSpan(start + 6)));
        Assert.Equal(one.Composition.Bytes, one.Memory.Length);
    }

    [Fact]
    public void AScriptReferringToAMissingScriptIsNotPlacedNorIsWhatReferstoIt()
    {
        var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
        var composition = registry.Place(
        [
            (Key("a:uses-missing"), Script("a", s => s.Call("gone:script").End())),
            (Key("b:uses-a"), Script("b", s => s.Goto("a:uses-missing"))),
            (Key("c:fine"), Script("c", s => s.End())),
        ], (_, _) => Base, (_, _) => { });

        Assert.Equal([Key("c:fine")], composition.Placed.Keys);
        Assert.Contains("gone:script, which no loaded mod defines", composition.Missing[Key("a:uses-missing")]);
        Assert.Contains("a:uses-missing, which was not placed", composition.Missing[Key("b:uses-a")]);
        Assert.Equal(Base, composition.Placed[Key("c:fine")]);
        Assert.Equal(Key("c:fine"), registry.ScriptAt(Base));
        Assert.Null(registry.ScriptAt(Base + 1));
    }

    [Fact]
    public void AddressesAreRefusedWithTheReasonUntilAndUnlessPlaced()
    {
        var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
        registry.Define(Key("a:one"), Script("a", s => s.Call("gone:script").End()));
        Assert.Contains("as the game starts", Assert.Throws<InvalidOperationException>(() => registry.AddressOf(Key("a:one"))).Message);
        Assert.Throws<InvalidOperationException>(() => registry.Define(Key("a:one"), Script("a", s => s.End())));

        NativeMemory.Reset();
        try
        {
            // Mod "a" is not loaded, so its script goes with it
            registry.Compose();
            Assert.Throws<KeyNotFoundException>(() => registry.AddressOf(Key("a:one")));
            Assert.Empty(registry.Composition!.Placed);
            Assert.Throws<InvalidOperationException>(() => registry.Define(Key("a:late"), Script("a", s => s.End())));
        }
        finally
        {
            NativeMemory.Reset();
        }
    }

    [Fact]
    public void AScriptFunctionSetsTheContextMembersTheScriptReadsNext()
    {
        var layout = new ScriptContextLayout(_encoding);
        var descriptor = _encoding.Layout.Descriptor;
        Guest.Clear(Context, descriptor.Struct("ScriptContext").Size);
        int data = descriptor.Struct("ScriptContext")["data"].Offset;
        Guest.U32(Context + (uint)data + 8, 0xCAFEF00D);

        var call = new ScriptCall(null!, layout, null!, Context, "m:script");
        Assert.Equal(0xCAFEF00Du, call.Data(2));
        call.SetData(3, 42);
        call.SetCondition(true);
        call.WaitForNextFrame();

        Assert.Equal(42u, Memory.Peek<uint>(Context + (uint)data + 12));
        Assert.Equal(1, Memory.Peek<byte>(Context + (uint)descriptor.Struct("ScriptContext")["comparisonResult"].Offset));
        var wait = descriptor.Struct("ScriptContext")["waitAfterCallNative"];
        Assert.Equal(1 << wait.BitShift, Memory.Peek<byte>(Context + (uint)wait.Offset) & (1 << wait.BitShift));
        Assert.Equal(0, Memory.Peek<byte>(Context + (uint)wait.Offset) & ~(1 << wait.BitShift));  // breakOnTrainerBattle untouched

        call.SetCondition(false);
        Assert.Equal(0, Memory.Peek<byte>(Context + (uint)descriptor.Struct("ScriptContext")["comparisonResult"].Offset));
        Assert.Throws<ArgumentOutOfRangeException>(() => call.Data(4));
    }

    private ScriptProgram Script(string owner, Action<ScriptBuilder> build)
    {
        var builder = new ScriptBuilder(_encoding, owner);
        build(builder);
        return builder.Build();
    }

    private (ScriptComposition Composition, byte[] Memory) Compose(params (string Key, ScriptProgram Program)[] scripts)
    {
        var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
        byte[] memory = new byte[scripts.Sum(s => s.Program.Length)];
        int offset = 0;
        var composition = registry.Place([.. scripts.Select(s => (Key(s.Key), s.Program))],
            (_, size) => { uint address = Base + (uint)offset; offset += size; return address; },
            (address, bytes) => bytes.CopyTo(memory.AsSpan((int)(address - Base))));
        return (composition, memory);
    }

    private static ContentKey Key(string text) => ContentKey.Parse(text);

    [Fact]
    public void DurableScriptReferencesFollowTheirKeyWhenOtherScriptsChange()
    {
        NativeMemory.Reset();
        try
        {
            var key = Key("story:dialogue");
            var pointers = new GuestPointers(_ => true);
            void Write(uint address, byte[] bytes)
            {
                Assert.True(NativeMemory.TryGetSpan(address, bytes.Length, out var span));
                bytes.CopyTo(span);
            }
            var dialogue = Script("story", s => s.SetVar("VAR_RESULT", 7).Return());
            var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
            var composed = registry.Place([(Key("earlier:unrelated"), Script("earlier", s => s.End())), (key, dialogue)],
                ScriptRegistry.AllocateScript, Write);
            uint original = composed.Placed[key];
            Assert.Equal(key, registry.ScriptAt(original + 5));
            byte[] reference;
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, Encoding.UTF8, true)) pointers.Write(writer, original + 5, "npc.script");
                reference = stream.ToArray();
            }
            NativeMemory.Reset();
            NativeMemory.Allocate(70000, "other:changed-resource");
            using (var reader = new BinaryReader(new MemoryStream(reference)))
            {
                var missing = Assert.Throws<UnavailableDurableReferenceException>(() => pointers.Read(reader, "npc.script"));
                Assert.Equal("platform:script/story:dialogue", missing.Owner);
                Assert.Equal(0, missing.Ordinal);
                Assert.Equal(5u, missing.Offset);
            }
            var next = new ScriptRegistry(_encoding, _log.Add, _log.Add).Place(
                [(key, dialogue), (Key("other:new-script"), Script("other", s => s.End()))], ScriptRegistry.AllocateScript, Write);
            uint restored = next.Placed[key];
            Assert.NotEqual(original, restored);
            using (var reader = new BinaryReader(new MemoryStream(reference)))
                Assert.Equal(restored + 5, pointers.Read(reader, "npc.script"));
            NativeMemory.Reset();
            ScriptRegistry.AllocateScript(key, 4); // The same identity with a too-short resource is unavailable, never another script.
            using (var reader = new BinaryReader(new MemoryStream(reference)))
                Assert.Throws<UnavailableDurableReferenceException>(() => pointers.Read(reader, "npc.script"));
        }
        finally { NativeMemory.Reset(); }
    }

    [Fact]
    public void DefiningAnEmptyScriptIsRefused()
    {
        var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
        var e = Assert.Throws<ArgumentException>(() => registry.Define(Key("a:empty"), Script("a", _ => { })));
        Assert.Contains("a:empty is empty", e.Message);
        registry.Define(Key("a:empty"), Script("a", s => s.End())); // the refused one took no key
    }

    [Fact]
    public void AnEmptyOrUnlinkableScriptFailsOnlyItselfAndWhatRefersToIt()
    {
        var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
        var allocated = new List<ContentKey>();
        var composition = registry.Place(
        [
            (Key("a:empty"), Script("a", _ => { })),
            (Key("b:shop"), Script("b", s => s.Pokemart([ContentRef.Base("ITEM_NO_SUCH_ITEM")]).End())),
            (Key("b:warp"), Script("b", s => s.Warp(ContentRef.Base("MAP_NO_SUCH_MAP"), 0).End())),
            (Key("b:battle"), Script("b", s => s.TrainerBattle(new TrainerBattle(ContentRef.Base("TRAINER_NO_SUCH_TRAINER"))).End())),
            (Key("c:calls-shop"), Script("c", s => s.Call("b:shop").End())),
            (Key("c:calls-empty"), Script("c", s => s.Goto("a:empty"))),
            (Key("d:fine"), Script("d", s => s.Pokemart([ContentRef.Base("ITEM_POTION")]).End())),
        ], (key, _) => { allocated.Add(key); return Base; }, (_, _) => { });

        Assert.Equal([Key("d:fine")], composition.Placed.Keys);
        Assert.Equal([Key("d:fine")], allocated);
        Assert.Equal("it is empty: it has no instruction", composition.Missing[Key("a:empty")]);
        Assert.Contains("item ITEM_NO_SUCH_ITEM", composition.Missing[Key("b:shop")]);
        Assert.Contains("map MAP_NO_SUCH_MAP", composition.Missing[Key("b:warp")]);
        Assert.Contains("trainer TRAINER_NO_SUCH_TRAINER", composition.Missing[Key("b:battle")]);
        Assert.Contains("b:shop, which was not placed", composition.Missing[Key("c:calls-shop")]);
        Assert.Contains("a:empty, which was not placed", composition.Missing[Key("c:calls-empty")]);
    }

    [Fact]
    public void AddressOfGivesTheReasonAScriptOfALoadedModWasNotPlaced()
    {
        NativeMemory.Reset();
        try
        {
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });
            string mod = session[0].Manifest.Id;
            var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add);
            registry.Define(Key($"{mod}:shop"), Script(mod, s => s.Pokemart([ContentRef.Base("ITEM_NO_SUCH_ITEM")]).End()));
            registry.Define(Key($"{mod}:hello"), Script(mod, s => s.Call($"{mod}:shop").End()));
            registry.Define(Key($"{mod}:fine"), Script(mod, s => s.End()));

            registry.Compose();

            Assert.Contains($"{mod}:fine", registry.Composition!.Placed.Keys.Select(k => k.ToString()));
            var shop = Assert.Throws<InvalidOperationException>(() => registry.AddressOf(Key($"{mod}:shop")));
            Assert.Contains("was not placed: it names item ITEM_NO_SUCH_ITEM", shop.Message);
            var hello = Assert.Throws<InvalidOperationException>(() => registry.AddressOf(Key($"{mod}:hello")));
            Assert.Contains($"was not placed: it refers to {mod}:shop, which was not placed", hello.Message);
            Assert.Contains(_log, line => line.Contains($"Script {mod}:shop was not placed: it names item ITEM_NO_SUCH_ITEM"));
        }
        finally
        {
            NativeMemory.Reset();
        }
    }

    [Fact]
    public void AddressOfAndRunGiveTheCauseWhenCompositionItselfFails()
    {
        NativeMemory.Reset();
        try
        {
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, _ => { });
            string mod = session[0].Manifest.Id;
            // The host's game functions with a specials table that ends before it starts: ScriptGameFunctions.Special throws
            // InvalidDataException, which is no unresolved reference, so composing every mod's scripts fails
            var addresses = new Dictionary<string, uint> { ["HealPlayerParty"] = 0x08001000, ["gSpecials"] = 0x08002000, ["gSpecialsEnd"] = 0x08001000 };
            var functions = new ScriptGameFunctions(name => addresses.TryGetValue(name, out uint a) ? a : null, _ => 0);
            var registry = new ScriptRegistry(_encoding, _log.Add, _log.Add, functions);
            registry.Define(Key($"{mod}:special"), Script(mod, s => s.Special("HealPlayerParty").End()));
            registry.Define(Key($"{mod}:fine"), Script(mod, s => s.End()));

            var thrown = Assert.Throws<InvalidDataException>(registry.Compose);
            Assert.Contains("specials table", thrown.Message);
            Assert.Null(registry.Composition);

            var address = Assert.Throws<InvalidOperationException>(() => registry.AddressOf(Key($"{mod}:fine")));
            Assert.Equal($"Script {mod}:fine has no address: composing the mods' scripts failed: {thrown.Message.TrimEnd('.')}.", address.Message);
            var scripts = new GameScripts(ModSession.Attach(session[0]), registry);
            InvalidOperationException? run = null;
            Threads.InContext(new LibRecomp.RecompContext { R13 = 0x03007E00 }, ctx => run = Assert.Throws<InvalidOperationException>(() => scripts.Run(ctx, "fine")));
            Assert.Equal(address.Message, run!.Message);
        }
        finally
        {
            NativeMemory.Reset();
        }
    }
}
