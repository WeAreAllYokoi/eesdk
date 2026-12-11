using System.Reflection;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Name-based hooks go through the attaching mod's Mod API and share one chain with compile-time hooks.</summary>
public sealed class HookTests
{
    // A mod compiled against the fake game, the way mods hooked before the SDK: mod.Hook(ref Funcs.Patches.X, ...)
    private static readonly Lazy<Type> CompiledMod = new(() =>
    {
        var game = FakeGame.Game;
        byte[] image = Compiler.Compile("CompiledHooks", """
            using System.Collections.Generic;
            using LibRecomp;
            using LibRecomp.Mods;
            public static class CompiledHooks
            {
                public static void HookChainTarget(Mod mod, List<string> log) => mod.Hook(ref RecompiledFuncs.Funcs.Patches.ChainTarget, ctx => log.Add("compiled hook"));
                public static void ReplaceTwice(Mod mod) => mod.Replace(ref RecompiledFuncs.Funcs.Patches.ReplacedTwice, ctx => ctx.R0 = 2);
                public static void PatchDirectOnly() => RecompiledFuncs.Funcs.Patches.DirectOnly = ctx => RecompiledFuncs.Funcs.Log.Add("project patch");
            }
            """, game.Image);
        var context = (GameLoadContext)System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(game.Assembly)!;
        return context.Add(image).GetType("CompiledHooks")!;
    });

    private static ExpansionGame Attach(Mod mod) => SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);

    [Fact]
    public void HooksWrappersAndReturnHooksJoinTheCompileTimeChainInR1Order()
    {
        var game = FakeGame.Game;
        var log = game.Log;
        log.Clear();
        CompiledMod.Value.GetMethod("HookChainTarget")!.Invoke(null, [ModApiMod.RuntimeOf(TestMods.A), log]);
        var a = Attach(ModApiMod.RuntimeOf(TestMods.A));
        var b = Attach(ModApiMod.RuntimeOf(TestMods.B));
        a.Functions.Hook("ChainTarget", ctx => log.Add("sdk hook a0=" + ctx.Argument(0)));
        b.Functions.HookReturn("ChainTarget", ctx => log.Add("sdk return r0=" + ctx.Result));
        // sdk-test-b above sdk-test-a while the wrappers go in: b's is outside a's
        TestMods.InTheList();
        ModManager.SetIndex("sdk-test-b", 0);
        b.Functions.Wrap("ChainTarget", (ctx, next) =>
        {
            log.Add("outer before");
            next();
            log.Add("outer after");
        });
        a.Functions.Wrap("ChainTarget", (ctx, next) =>
        {
            log.Add("inner before");
            next();
            ctx.Result += 5;
            log.Add("inner after");
        });
        ModManager.SetIndex("sdk-test-a", 0); // the order wrappers nest in was fixed as they went in

        var ctx = new RecompContext { R0 = 3 };
        game.Function("ChainTarget")(ctx);

        Assert.Equal(["compiled hook", "sdk hook a0=3", "outer before", "inner before", "body", "inner after", "outer after", "sdk return r0=15"], log);
        Assert.Equal(15u, ctx.R0);

        // One slot, now the mod runtime's dispatcher for both kinds of hook
        var slot = (RecompFunc)game.Funcs.GetNestedType("Patches")!.GetField("ChainTarget")!.GetValue(null)!;
        Assert.Equal("PatchedFunction", slot.Target!.GetType().Name);
    }

    [Fact]
    public void ReplacingAFunctionAnotherModReplacedIsTheR1Conflict()
    {
        CompiledMod.Value.GetMethod("ReplaceTwice")!.Invoke(null, [ModApiMod.RuntimeOf(TestMods.A)]);
        var b = Attach(ModApiMod.RuntimeOf(TestMods.B));
        var e = Assert.Throws<InvalidDataException>(() => b.Functions.Replace("ReplacedTwice", ctx => ctx.Result = 3));
        Assert.Contains("ReplacedTwice, which sdk-test-a replaces too", e.Message);
    }

    [Fact]
    public void AFunctionTheProjectPatchesCanBeWrappedButNotReplaced()
    {
        var game = FakeGame.Game;
        game.Log.Clear();
        CompiledMod.Value.GetMethod("PatchDirectOnly")!.Invoke(null, null);
        var c = Attach(ModApiMod.RuntimeOf(TestMods.C));
        Assert.Contains("which the project patches", Assert.Throws<InvalidDataException>(() => c.Functions.Replace("DirectOnly", _ => { })).Message);
        c.Functions.Wrap("DirectOnly", (_, next) =>
        {
            game.Log.Add("wrapper");
            next();
        });
        game.Function("DirectOnly")(new RecompContext());
        Assert.Equal(["wrapper", "project patch"], game.Log);
    }

    [Fact]
    public void WhatAHookThrowsIsBlamedOnItsMod()
    {
        var b = Attach(ModApiMod.RuntimeOf(TestMods.B));
        b.Functions.Hook("ThrowTarget", _ => throw new InvalidOperationException("from the hook"));
        var e = Assert.Throws<InvalidOperationException>(() => FakeGame.Game.Function("ThrowTarget")(new RecompContext()));
        Assert.True(ModManager.TryFindFaultingMod(e, out string? mod, out string? where));
        Assert.Equal(("sdk-test-b", "ThrowTarget"), (mod, where));
    }

    [Fact]
    public void UnknownAndAmbiguousFunctionsAreRefusedByName()
    {
        var a = Attach(ModApiMod.RuntimeOf(TestMods.A));
        Assert.Contains("has no function", Assert.Throws<ArgumentException>(() => a.Functions.Hook("NotAFunction", _ => { })).Message);
        Assert.Contains("more than one", Assert.Throws<ArgumentException>(() => a.Functions.Hook("sFunc", _ => { })).Message);
        Assert.True(a.Functions.Exists("ChainTarget"));
        Assert.False(a.Functions.Exists("sFunc"));
        a.Functions.Require("ChainTarget", "FlagSet");
        Assert.Contains("NotAFunction, AlsoMissing", Assert.Throws<InvalidOperationException>(() => a.Functions.Require("ChainTarget", "NotAFunction", "AlsoMissing")).Message);
    }

    [Fact]
    public void TheSdkWritesNoPatchSlotItself()
    {
        // The only stores into a patch slot are the mod runtime's, through the ref the SDK hands
        // Mod.Hook/HookReturn/Wrap/Replace. The SDK has no FieldInfo.SetValue and emits no stsfld, so it cannot write
        // Funcs.Patches.X past the Mod API. The hook APIs live in the platform layer (ADMG101.Modding); the SDK must not write
        // slots either.
        foreach (var sdk in References(typeof(ExpansionSdk).Assembly.Location))
        {
            Assert.NotEqual(("SetValue", "FieldInfo"), sdk);
            Assert.NotEqual(("Stsfld", "OpCodes"), sdk);
        }

        var references = References(typeof(GameFunctions).Assembly.Location);
        static List<(string Name, string Parent)> References(string path)
        {
        using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(path));
        var reader = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
        return reader.MemberReferences.Select(h => reader.GetMemberReference(h)).Select(m => (
            Name: reader.GetString(m.Name),
            Parent: m.Parent.Kind == System.Reflection.Metadata.HandleKind.TypeReference ? reader.GetString(reader.GetTypeReference((System.Reflection.Metadata.TypeReferenceHandle)m.Parent).Name) : "")).ToList();
        }
        Assert.DoesNotContain(("SetValue", "FieldInfo"), references);
        Assert.DoesNotContain(("Stsfld", "OpCodes"), references);
        Assert.Contains(("Ldsflda", "OpCodes"), references);
        Assert.Contains(("Hook", "Mod"), references);
        Assert.Contains(("HookReturn", "Mod"), references);
        Assert.Contains(("Wrap", "Mod"), references);
        Assert.Contains(("Replace", "Mod"), references);
    }
}
