using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Data;

/// <summary>
/// The precomputed member readers every generated view reads through (ViewFields.g.cs declares one per member).
/// <see cref="ExpansionSdk"/> binds them to the running build's layout; until then a read throws. Each reader is bound with the
/// API type its view property returns: a member the build no longer has, or one that no longer fits that type
/// (<see cref="FieldFit"/>), leaves the reader unavailable with the exact reason, so memory is never read as the old type.
/// </summary>
internal static partial class ViewFields
{
    private const string NoBuild = "No Emerald Expansion build with an API descriptor is registered, so no view can be read: the views take their offsets from the running build's descriptor.";

    // A property over a nested holder: the generated half's field initializers may run before this half's
    private static FieldAccess NoLayout => Unbound.Instance;

    internal static StructLayout Require(StructLayout? layout, string name) =>
        layout ?? throw new NotSupportedException(ExpansionSdk.Layout is { } registered ? $"{registered.Identity.GameId} has no struct {name}." : NoBuild);

    internal static uint Element(uint address, int index, int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return checked(address + (uint)index * (uint)size);
    }

    private static StructLayout? Struct(SdkLayout? layout, string name) => layout?.Structs.GetValueOrDefault(name);

    private static FieldAccess Field(SdkLayout? layout, string structName, string fieldName, string? apiType)
    {
        if (layout is null)
        {
            return NoLayout;
        }

        if (!layout.Structs.TryGetValue(structName, out var s) || !s.TryGetField(fieldName, out var field))
        {
            return FieldAccess.Unavailable($"{layout.Identity.GameId} has no {structName}.{fieldName}.");
        }

        if (apiType is not null && !FieldFit.Fits(field, apiType, out string reason))
        {
            return FieldAccess.Unavailable($"{structName}.{fieldName} {reason} at 0x{field.Offset:X} in {layout.Identity.GameId}; this SDK reads it as {apiType}.");
        }

        return s.Access(fieldName);
    }

    private static class Unbound
    {
        internal static readonly FieldAccess Instance = FieldAccess.Unavailable(NoBuild);
    }
}
