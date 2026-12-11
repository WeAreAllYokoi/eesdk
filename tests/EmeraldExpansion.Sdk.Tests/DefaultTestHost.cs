using System.Runtime.CompilerServices;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Binds a test host before any test runs, as the host's plugin binds the SDK before anything uses it, so a test that only
/// reads the SDK's layouts or descriptors doesn't depend on another test having bound one first. A test that needs its own
/// game binds its own context over this one.
/// </summary>
internal static class DefaultTestHost
{
    [ModuleInitializer]
    internal static void Bind() => SdkTestHost.Bind(TestMods.C, FakeGame.Game.Binding);
}
