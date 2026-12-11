using ADMG101.ModApi.Plugins;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// The host the SDK runs in, as ModApi gives it: the plugin context and the SDK's own mod, bound when the host starts the
/// plugin (<see cref="ExpansionSdkPlugin.Register"/>), and the running game's content registry once the plugin installs it.
/// Every service the SDK takes from the host comes through here.
/// </summary>
internal static class SdkHost
{
    private static readonly Lock Sync = new();
    private static IPluginContext? s_context;
    private static IContentRegistry? s_registry;

    /// <summary>The plugin context.</summary>
    /// <exception cref="InvalidOperationException">No host has started the SDK.</exception>
    public static IPluginContext Context
    {
        get
        {
            lock (Sync)
            {
                return s_context ?? throw new InvalidOperationException("The Emerald Expansion SDK has no host: it runs as a game SDK plugin the host starts.");
            }
        }
    }

    /// <summary>Whether a host has started the SDK.</summary>
    public static bool IsBound
    {
        get
        {
            lock (Sync)
            {
                return s_context is not null;
            }
        }
    }

    /// <summary>The SDK's own mod, which owns its hooks and provides its services.</summary>
    public static Mod Mod => Context.Mod;

    /// <summary>The running game's content registry, or null on a build without one or before the plugin installs it.</summary>
    public static IContentRegistry? Registry
    {
        get
        {
            lock (Sync)
            {
                return s_registry;
            }
        }

        set
        {
            lock (Sync)
            {
                s_registry = value;
            }
        }
    }

    /// <summary>Binds the host's context; the host, or a test, calls it before anything else.</summary>
    public static void Bind(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        lock (Sync)
        {
            s_context = context;
            s_registry = null;
        }
    }

    /// <summary>Forgets the host and the registry, for tests.</summary>
    public static void Reset()
    {
        lock (Sync)
        {
            s_context = null;
            s_registry = null;
        }
    }
}
