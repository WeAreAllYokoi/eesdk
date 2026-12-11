using System.Runtime.CompilerServices;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// A value the SDK keeps for each game's machine, such as guest memory it allocated while the game ran: that memory is at an
/// address only that machine has. In a process of one game there is one machine, so there is one value.
/// </summary>
internal sealed class PerMachine<T>
    where T : class, new()
{
    private ConditionalWeakTable<object, T> _values = [];

    /// <summary>
    /// The value of the machine the calling thread runs, created with <c>new T()</c> the first time. In a process that runs
    /// several games, a thread with no machine bound gets an <see cref="InvalidOperationException"/>.
    /// </summary>
    public T Current => _values.GetValue(Guest.Machine.Current, static _ => new T());

    /// <summary>Forgets every machine's value.</summary>
    public void Clear() => _values = [];
}
