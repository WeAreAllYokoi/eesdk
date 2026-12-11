namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private object? _initializationLock;

    /// <summary>
    /// The object in <paramref name="target"/>, made by <paramref name="create"/> the first time, once however many threads
    /// read it together. Feature constructors register native functions, install hooks and subscribe to
    /// <see cref="Mod.Resetting"/>; the two-argument <see cref="LazyInitializer.EnsureInitialized{T}(ref T, Func{T})"/>
    /// may run a factory on each racing thread and keep one result, which would leave the others' registrations behind.
    /// A factory that throws stores nothing, so the next read tries again.
    /// </summary>
    internal T CreateOnce<T>(ref T? target, Func<T> create)
        where T : class => LazyInitializer.EnsureInitialized(ref target, ref _initializationLock, create);
}
