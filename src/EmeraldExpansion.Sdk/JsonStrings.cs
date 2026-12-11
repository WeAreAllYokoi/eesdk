using System.Text.Json;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Reads JSON strings that a layout or a mod's file must contain. A JSON <c>null</c> where a string is required throws
/// <see cref="InvalidOperationException"/>, the same exception <see cref="JsonElement.GetString"/> throws for a value of
/// the wrong kind, so the readers' error handling reports both alike.
/// </summary>
internal static class JsonStrings
{
    /// <summary>Returns the string value of <paramref name="element"/>, which must not be JSON <c>null</c>.</summary>
    internal static string RequiredString(this JsonElement element) =>
        element.GetString() ?? throw new InvalidOperationException("A JSON value is null where a string is required.");

    /// <summary>Returns the string value of the named property, which must exist and must not be JSON <c>null</c>.</summary>
    internal static string RequiredString(this JsonElement element, string property) =>
        element.GetProperty(property).GetString()
        ?? throw new InvalidOperationException($"The JSON property \"{property}\" is null where a string is required.");
}
