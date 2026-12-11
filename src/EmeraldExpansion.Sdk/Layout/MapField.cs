using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Layout;

/// <summary>
/// A struct's map member, read at the registered build's width: one 32-bit <c>MapId</c> from build 37, a group and a
/// number in builds before it (read unsigned, as the game uses them).
/// </summary>
internal sealed class MapField
{
    private readonly FieldAccess? _mapId;
    private readonly FieldAccess? _group;
    private readonly FieldAccess? _num;

    /// <summary>The map member of <paramref name="structName"/>.</summary>
    /// <exception cref="KeyNotFoundException">The struct has neither a MapId member nor a group and a number.</exception>
    public MapField(SdkLayout layout, string structName, string mapIdField = "mapId", string groupField = "mapGroup", string numField = "mapNum")
    {
        var layoutOfStruct = layout.Struct(structName);
        if (layoutOfStruct.TryGetField(mapIdField, out _))
        {
            _mapId = layoutOfStruct.Access(mapIdField);
        }
        else
        {
            _group = layoutOfStruct.Access(groupField);
            _num = layoutOfStruct.Access(numField);
        }
    }

    /// <summary>The map of the struct at <paramref name="structAddress"/>.</summary>
    public MapId Read(uint structAddress) => (_mapId, _group, _num) switch
    {
        ({ } mapId, _, _) => new MapId(mapId.ReadUInt(structAddress)),
        (null, { } group, { } num) => new MapId((int)group.ReadUInt(structAddress), (int)num.ReadUInt(structAddress)),
        // The constructor binds one or the other
        _ => throw new InvalidOperationException("The map member is bound to neither a MapId nor a group and a number."),
    };
}
