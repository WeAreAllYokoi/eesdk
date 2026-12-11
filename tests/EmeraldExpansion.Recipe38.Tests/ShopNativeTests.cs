using System.Reflection;
using System.Text.Json;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Registry;
using ADMG101.Modding.Persistence;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string DynamicShopFeature = "shops/dynamic-shop";

    // Executable selector shops/dynamic-shop. Isolated private save, registry and player state; a real map entered through the
    // game's own CB2_ReturnToField; the shop opened by its defined script (lockall, pokemart, callnative, releaseall) and driven
    // with keys through the native shop menu, Buy menu, quantity dialogue, Yes/No, money and bag consumers and the map reload
    // that returns to the shop. Nothing is completed by hand: completion is the script's own callnative after the game's Quit.
    private static void VerifyDynamicShop(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        var descriptor = game.Layout.Descriptor;
        uint potion = Named("ITEM_POTION"), greatBall = Named("ITEM_GREAT_BALL"), fullHeal = Named("ITEM_FULL_HEAL");
        const uint highItem = 70000, highPrice = 500, potionShopPrice = 111, fullHealGlobalPrice = 640;

        // Composition while the mods load: a registered item above 65535, a badge-gated item, a global price, two shops
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "dynamic-shop-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var highKey = new ContentKey("native-proof-a", "shop-glimmer");
        var seeded = new RegistryMap(descriptor.Identity.GameId);
        seeded.Set(ExpansionContent.Items, highKey, highItem);
        var seed = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        seed.Store.RegisterPlatformSection(RegistryMap.Section, seeded.Serialize);
        seed.Store.Commit(new Dictionary<string, byte[]>(), _ => false);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor).Where(kind => kind.Name == ExpansionContent.Items),
            _ => throw new InvalidOperationException("This fixture copies an existing item and declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);
        var content = registry.For("native-proof-a");
        content.Add(ExpansionContent.Items, highKey.Name, row => row.CopyFrom(ContentRef.Base("ITEM_POTION")).Set("price", highPrice));
        content.Patch(ExpansionContent.Items, ContentRef.Base("ITEM_GREAT_BALL"), row => row.SetShopCriterion(ShopProgress.Badges(game, 1)));
        content.Patch(ExpansionContent.Items, ContentRef.Base("ITEM_FULL_HEAL"), row => row.Set("price", fullHealGlobalPrice));
        ScriptRegistry.Install(ScriptEncoding.For(game.Layout), _ => { }, _ => { });
        var corner = game.Shops.Define("corner", new ShopDefinition
        {
            Items = ShopList.Custom(ContentRef.Base("ITEM_POTION"), ContentRef.Base("ITEM_GREAT_BALL"), ContentRef.Added(highKey), ContentRef.Base("ITEM_FULL_HEAL")),
            BuyPrices = new Dictionary<ContentRef, uint> { [ContentRef.Base("ITEM_POTION")] = potionShopPrice },
        });
        var general = game.Shops.Define("general", new ShopDefinition { Items = ShopList.Default });
        Relocations.Freeze();
        Assert.Equal(highPrice, Call("GetItemPrice", highItem)); // The composed row is the item's real data
        // Sell prices before any shop opens; the sell fraction is the build's generation setting, read from the Potion.
        uint potionSellBefore = Call("GetItemSellPrice", potion), fullHealSellBefore = Call("GetItemSellPrice", fullHeal);
        uint sellFactor = (uint)game.Items[(int)potion].Price / potionSellBefore;
        Assert.Equal(fullHealGlobalPrice / sellFactor, fullHealSellBefore); // the global price is what selling uses

        // Observation only: each wrapper runs the native function it wraps
        var stocked = new List<uint[]>();
        int freed = 0;
        game.Functions.Wrap("TryBuildDynamicShopItemList", (call, next) =>
        {
            uint listPointer = call.Argument(0), countPointer = call.Argument(1);
            next();
            uint list = Memory.Read32(listPointer);
            stocked.Add([.. Enumerable.Range(0, Memory.Read16(countPointer)).Select(i => Memory.Read32(list + (uint)(4 * i)))]);
            Assert.Equal(0u, Memory.Read32(list + (uint)(4 * Memory.Read16(countPointer)))); // ITEM_NONE after the stock
        });
        game.Functions.Wrap("TryFreeDynamicShopItemList", (_, next) => { freed++; next(); });
        var listedPrice = new Dictionary<uint, uint>();
        uint? listingItem = null;
        game.Functions.Wrap("BuyMenuPrintPriceInList", (call, next) => { listingItem = call.Argument(1); try { next(); } finally { listingItem = null; } });
        game.Functions.Wrap("ConvertIntToDecimalStringN", (call, next) =>
        {
            if (listingItem is { } item) listedPrice[item] = call.Argument(1); // the price string the list shows
            next();
        });
        // The quantity dialogue's total (the money box prints through PrintMoneyAmount too, so only this caller counts)
        var quantityTotals = new List<uint>();
        bool inQuantity = false;
        game.Functions.Wrap("BuyMenuPrintItemQuantityAndPrice", (_, next) => { inQuantity = true; try { next(); } finally { inQuantity = false; } });
        game.Functions.Wrap("PrintMoneyAmount", (call, next) => { if (inQuantity) quantityTotals.Add(call.Argument(3)); next(); });
        var charged = new List<uint>();
        game.Functions.Wrap("RemoveMoney", (call, next) => { charged.Add(call.Argument(1)); next(); });

        uint main = game.Symbols.Address("gMain");
        var mainLayout = game.Layout.Struct("Main");
        uint Member(string name) => main + (uint)mainLayout[name].Offset;
        uint callback1 = Member("callback1"), callback2 = Member("callback2"), vblank = Member("vblankCallback");
        uint newKeys = Member("newKeys"), heldKeys = Member("heldKeys"), repeatKeys = Member("newAndRepeatedKeys");
        const ushort A = 0x1, B = 0x2, Down = 0x80;
        int frames = 0;
        void Invoke(uint address, string label)
        {
            if (address != 0) GuestCall.Invoke(context, label, Recomp.LookupFunc(address), []);
        }
        void Frame(ushort keys = 0)
        {
            // The main loop's order: keys, the frame boundary, callback1, callback2, then VBlank and the GPU/DMA services
            Memory.Write16(newKeys, keys);
            Memory.Write16(heldKeys, keys);
            Memory.Write16(repeatKeys, keys);
            Call("Overworld_SendKeysToLinkIsRunning");
            Invoke(Memory.Read32(callback1), "shop native callback1");
            Invoke(Memory.Read32(callback2), "shop native callback2");
            // With interrupts masked, as in the VBlank interrupt: a hardware VBlank raised during its own sprite copies would run it again nested
            const uint ime = 0x04000208; // REG_IME
            ushort enabled = Memory.Read16(ime);
            Memory.Write16(ime, 0);
            try { Invoke(Memory.Read32(vblank), "shop native VBlank"); }
            finally { Memory.Write16(ime, enabled); }
            Call("CopyBufferedValuesToGpuRegs");
            Call("ProcessDma3Requests");
            frames++;
        }
        void Until(Func<bool> done, string what, ushort key = 0, int limit = 900)
        {
            // A held key is pressed on alternate frames so each press is a new press
            for (int i = 0; !done(); i++)
            {
                if (i >= limit) throw new TimeoutException($"Shop scene did not reach: {what} (callback2 {game.Symbols.Function(Memory.Read32(callback2))}).");
                Frame(key != 0 && i % 2 == 0 ? key : (ushort)0);
            }
        }
        void Press(ushort key) { Frame(key); Frame(); }
        bool TaskActive(string task) => Call("FuncIsActiveTask", game.Symbols.Address(task) | 1u) != 0;
        bool OnCallback(string function) => (Memory.Read32(callback2) & ~1u) == game.Symbols.Address(function);
        // Map loads move the save blocks (MoveSaveBlocks_ResetHeap), so the money field is located at each use.
        uint MoneyField() => Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["money"].Offset;
        uint Money() => Call("GetMoney", MoneyField());
        uint InBag(uint item) => Call("CountTotalItemQuantityInBag", item);

        var allocations = new List<uint>();
        uint Allocate(int size, string label)
        {
            uint address = NativeMemory.Allocate(size, "native-proof-shop-" + label);
            allocations.Add(address);
            return address;
        }
        try
        {
            // Isolated player state: private save blocks, a valid name, empty bag, 3000 money
            Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), Allocate(game.Layout.Struct("SaveBlock1").Size, "save1"));
            uint save2 = Allocate(game.Layout.Struct("SaveBlock2").Size, "save2");
            Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), save2);
            Memory.Write32(game.Symbols.Address("gSaveBlock3Ptr"), Allocate(game.Layout.Struct("SaveBlock3").Size, "save3"));
            uint playerName = save2 + (uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset;
            Memory.Write8(playerName, 0xBB); Memory.Write8(playerName + 1, 0xFF);
            Call("InitHeap", Allocate(0x80000, "heap"), 0x80000);
            Call("SetDefaultFontsPointer");
            Call("ResetTasks");
            Call("ResetSpriteData");
            Call("ResetPaletteFade");
            Call("FreeAllSpritePalettes");
            Call("FieldEffectActiveListClear");
            typeof(Video).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [false]);
            typeof(APU).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            Call("m4aSoundInit");
            Call("InitIntrHandlers");
            Call("ClearDma3Requests");
            Call("ScriptContext_Init");
            Call("SetMoney", MoneyField(), 3000);
            Assert.Equal(3000u, Money());

            // A real map and player through the game's own map entry (CB2_LoadMap: DoMapLoadLoop, CB1_Overworld, CB2_Overworld)
            var map = game.Ids.Maps["MAP_LITTLEROOT_TOWN"];
            Call("SetWarpDestination", map.Value, 0xFFFFFFFF, 10, 10);
            Call("ResetInitialPlayerAvatarState");
            Memory.Write32(game.Symbols.Address("gFieldCallback"), 0); // the default warp exit
            Call("SetMainCallback2", game.Symbols.Address("CB2_LoadMap") | 1u);
            Until(() => OnCallback("CB2_Overworld") && game.IsFieldIdle(context), "an idle overworld");
            Assert.Equal(game.Symbols.Address("CB1_Overworld"), Memory.Read32(callback1) & ~1u);

            // Cancellation: a queued request never opens
            var cancelled = game.Shops.Request(corner);
            Assert.True(cancelled.Cancel());
            for (int i = 0; i < 10; i++) Frame();
            Assert.Equal(ShopRequestState.Cancelled, cancelled.State);
            Assert.False(TaskActive("Task_ShopMenu"));

            // The custom shop, opened by its script at the frame boundary
            var request = game.Shops.Request(corner);
            Assert.Equal(ShopRequestState.Queued, request.State);
            Until(() => TaskActive("Task_ShopMenu"), "the shop menu");
            Assert.Equal(ShopRequestState.Active, request.State);
            Assert.False(request.Cancel());
            Assert.NotEqual(0u, Call("ArePlayerFieldControlsLocked"));

            // Buy, without a badge: the badge-gated Great Ball is not stocked; the item above 65535 is
            Press(A);
            Until(() => OnCallback("CB2_BuyMenu") && TaskActive("Task_BuyMenu"), "the Buy menu");
            uint[] noBadge = stocked[^1];
            Assert.Equal([potion, highItem, fullHeal], noBadge);
            // Displayed prices: the shop-only price for Potion, the composed price for the high item, the global price for Full Heal
            Until(() => listedPrice.Count == 3, "the listed prices");
            Assert.Equal(potionShopPrice, listedPrice[potion]);
            Assert.Equal(highPrice, listedPrice[highItem]);
            Assert.Equal(fullHealGlobalPrice, listedPrice[fullHeal]);

            // Ordinary purchase: one Potion at the displayed price
            int totalsBefore = quantityTotals.Count;
            Press(A); // Potion
            Until(() => quantityTotals.Count > totalsBefore, "the quantity total", A);
            Assert.Equal(potionShopPrice, quantityTotals[^1]); // the quantity dialogue's total for 1
            Until(() => charged.Count == 1, "the Potion charge", A);
            Assert.Equal(potionShopPrice, charged[0]);
            Assert.Equal(3000u - potionShopPrice, Money());
            Assert.Equal(1u, InBag(potion));
            // The purchase message's task waits for A; the same task then returns to Task_BuyMenu (the list)
            Until(() => TaskActive("Task_BuyMenu"), "the item list again", A);

            // The registered item above 65535 through the same purchase
            Press(Down);
            Until(() => charged.Count == 2, "the high item charge", A);
            Assert.Equal(highPrice, charged[1]);
            Assert.Equal(3000u - potionShopPrice - highPrice, Money());
            Assert.Equal(1u, InBag(highItem));
            Assert.NotEqual(0u, Call("CheckBagHasItem", highItem, 1));
            Until(() => TaskActive("Task_BuyMenu"), "the item list again", A);

            // Refusal: one less than the Potion's shop price, so IsEnoughMoney refuses; nothing is taken or added
            Call("SetMoney", MoneyField(), potionShopPrice - 1);
            Press(0x40); // DPAD_UP, back to the Potion
            Press(A);
            Until(() => !TaskActive("Task_BuyMenu"), "the not-enough-money message");
            for (int i = 0; i < 120; i++) Frame();
            Assert.Equal(2, charged.Count);
            Assert.Equal(potionShopPrice - 1, Money());
            Assert.Equal(1u, InBag(potion));
            Until(() => TaskActive("Task_BuyMenu"), "the item list after the refusal", A);
            Call("SetMoney", MoneyField(), 3000);

            // Leave Buy: the stock is freed and the game returns to the field and the shop menu through its map reload
            Until(() => freed == 1, "the stock freed", B);
            Until(() => OnCallback("CB2_Overworld") && TaskActive("Task_ShopMenu"), "the shop menu after Buy");
            Assert.Equal(ShopRequestState.Active, request.State);

            // Progress changes the stock: with a badge, Buy stocks the Great Ball
            game.Flags.Set(context, game.Flags.IdOf("FLAG_BADGE01_GET"));
            Press(A);
            Until(() => stocked.Count == 2 && OnCallback("CB2_BuyMenu") && TaskActive("Task_BuyMenu"), "the Buy menu with a badge");
            Assert.Equal([potion, greatBall, highItem, fullHeal], stocked[^1]);
            Until(() => freed == 2, "the stock freed again", B);
            Until(() => OnCallback("CB2_Overworld") && TaskActive("Task_ShopMenu"), "the shop menu again");

            // Quit: the game's Quit resumes the script, whose callnative completes the request; the shop price ends with it
            Until(() => request.State == ShopRequestState.Completed, "the shop's completion", B);
            Until(() => game.IsFieldIdle(context), "the field after the shop", limit: 120);
            Assert.False(TaskActive("Task_ShopMenu"));
            Assert.Equal(0u, Call("ArePlayerFieldControlsLocked"));
            uint nativePotion = (uint)game.Items[(int)potion].Price;
            Assert.Equal(nativePotion, Call("GetItemPrice", potion)); // shop-only: Potion's own price outside that Buy menu
            Assert.Equal(potionSellBefore, Call("GetItemSellPrice", potion)); // and selling never saw the shop price
            Assert.Equal(fullHealGlobalPrice, Call("GetItemPrice", fullHeal)); // global: every shop and
            Assert.Equal(fullHealSellBefore, Call("GetItemSellPrice", fullHeal)); // the sell price

            // The default list in a second shop: the same global price is displayed there
            listedPrice.Clear();
            var generalRequest = game.Shops.Request(general);
            Until(() => TaskActive("Task_ShopMenu"), "the general shop menu");
            Press(A);
            Until(() => stocked.Count == 3 && OnCallback("CB2_BuyMenu") && TaskActive("Task_BuyMenu"), "the general Buy menu");
            uint defaultList = game.Symbols.Address("Pokemart_DefaultItemList");
            uint[] defaults = [.. Enumerable.Range(0, 64).Select(i => Memory.Read32(defaultList + (uint)(4 * i))).TakeWhile(id => id != 0)];
            Assert.Equal(7, defaults.Length); // the widened .4byte list reads as the seven items it lists
            Assert.Equal(defaults, stocked[^1]);
            Until(() => listedPrice.ContainsKey(fullHeal), "the general listed prices");
            Assert.Equal(fullHealGlobalPrice, listedPrice[fullHeal]);
            Until(() => freed == 3, "the general stock freed", B);
            Until(() => generalRequest.State == ShopRequestState.Completed, "the general shop's completion", B);

            string report = Environment.GetEnvironmentVariable("EE_R38_SHOP_REPORT") ?? Path.Combine(work, "native-dynamic-shop.json");
            File.WriteAllText(report, JsonSerializer.Serialize(new
            {
                status = "PASS", selector = DynamicShopFeature, frames, highItem,
                stock = new { noBadge, withBadge = stocked[1], general = stocked[2] },
                prices = new { potionShop = potionShopPrice, potionNative = nativePotion, high = highPrice, fullHealGlobal = fullHealGlobalPrice },
                charged,
                consumers = new[] { "ScriptContext_SetupScript", "ScrCmd_pokemart", "CreatePokemartMenu", "Task_ShopMenu", "CB2_InitBuyMenu",
                    "TryBuildDynamicShopItemList", "IsItemShopCriteriaFulfilled", "BuyMenuPrintPriceInList", "GetItemPrice", "Task_BuyMenu",
                    "IsEnoughMoney", "BuyMenuTryMakePurchase", "AddBagItem", "RemoveMoney", "TryFreeDynamicShopItemList", "CB2_ReturnToField",
                    "Task_HandleShopMenuQuit", "ScriptContext_Enable" },
                cases = new[] { "queued-cancel", "custom-list", "default-list", "badge-gated-stock", "high-id-stock-and-purchase", "ordinary-purchase",
                    "insufficient-money-refusal", "displayed-equals-charged", "shop-only-price", "global-price", "native-closure-completion" },
                pokeNewsActive = descriptor.TryGetNamedValue("POKENEWS_SLATEPORT", out long news) ? Call("IsPokeNewsActive", checked((uint)news)) != 0 : (bool?)null,
                nativeConsumersReplaced = false, installationOrSaveAccess = false,
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            foreach (uint address in allocations) NativeMemory.Free(address);
        }
    }
}
