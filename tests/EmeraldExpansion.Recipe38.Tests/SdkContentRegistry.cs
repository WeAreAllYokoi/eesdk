using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

internal static class SdkContentRegistry
{
    /// <summary>Installs <paramref name="registry"/> and gives it to the SDK, as the SDK's plugin does in the host.</summary>
    public static void InstallForSdk(this ContentRegistry registry, NativeSaveStore? store)
    {
        registry.Install(store);
        SdkHost.Registry = registry;
    }
}
