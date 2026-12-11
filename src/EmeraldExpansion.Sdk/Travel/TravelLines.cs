using System.Globalization;
using System.Text;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// What a fast-travel Captain says at each step of their script. Lines are wrapped to the two-line field message box at
/// run time by the game's <c>BreakStringAutomatic</c>, which scrolls a line at a time when a page runs past two lines;
/// <c>\p</c> starts a new page, and hand-placed <c>\n</c> and <c>\l</c> become spaces (with runs of spaces collapsed to
/// one). In any line, <c>{TICKET}</c> is replaced with the display name given to <see cref="FastTravel.AddTicket"/> (for
/// any other item it falls back to the item's constant without <c>ITEM_</c> with underscores as spaces, or an added
/// item's content name, so a Captain selling another item should write its name into <see cref="Sell"/> and
/// <see cref="Bought"/>), and <c>{PRICE}</c> is replaced with the price prefixed by the game's currency sign (<c>¥</c>).
/// Each formatted line may encode to at most 900 bytes, leaving room for placeholder expansion into <c>gStringVar4</c>
/// (1000 bytes).
/// </summary>
public sealed record TravelLines
{
    /// <summary>The default Captain dialogue, written for <see cref="TravelGate.Champion"/>; a Captain with other gates should replace <see cref="Locked"/> and <see cref="Sell"/>.</summary>
    public static TravelLines Default { get; } = new();

    /// <summary>Shown when none of this Captain's destinations is currently open.</summary>
    public string Locked { get; init; } = "Ahoy! My balloons fly to faraway lands!\\pBut only a Pokémon League Champion may ride.\\pCome back when you've proven yourself!";

    /// <summary>Yes/no prompt offering to sell a ticket while the money box is shown.</summary>
    public string Sell { get; init; } = "Ahoy, Champion! A {TICKET} costs just {PRICE}. Would you like one?";

    /// <summary>Shown right after charging the player and updating the money box, before the game's item-obtained message.</summary>
    public string Bought { get; init; } = "Here's your {TICKET}!";

    /// <summary>Shown after the player receives the ticket.</summary>
    public string Remind { get; init; } = "Show it to me whenever you're ready to fly.";

    /// <summary>Shown when the player says yes to buying a ticket but does not have enough money.</summary>
    public string NoMoney { get; init; } = "Oh! You don't have enough money.";

    /// <summary>Shown when the player declines to buy a ticket.</summary>
    public string Declined { get; init; } = "Come back anytime!";

    /// <summary>Prompt shown while the destination menu is open.</summary>
    public string Board { get; init; } = "Ready to fly? Where would you like to go?";

    /// <summary>Shown right after the player picks a destination and before departing.</summary>
    public string Go { get; init; } = "Hold on tight! Up, up and away!";

    /// <summary>Said when a trip to another server can't go ahead (that server is down, full or busy, or the save failed).</summary>
    public string Unavailable { get; init; } = "Hmm… The winds aren't right for that trip. Let's try again a little later.";

    internal (string Name, string Value)[] AllLines() =>
    [
        (nameof(Locked), Locked),
        (nameof(Sell), Sell),
        (nameof(Bought), Bought),
        (nameof(Remind), Remind),
        (nameof(NoMoney), NoMoney),
        (nameof(Declined), Declined),
        (nameof(Board), Board),
        (nameof(Go), Go),
        (nameof(Unavailable), Unavailable),
    ];

    internal void Validate()
    {
        if (Locked is null || Sell is null || Bought is null || Remind is null || NoMoney is null
            || Declined is null || Board is null || Go is null || Unavailable is null)
            throw new ArgumentException("Every line in TravelLines must be non-null.");
    }

    internal static string Format(string template, string? ticketName, uint price)
    {
        string result = template;
        if (result.Contains("{TICKET}", StringComparison.Ordinal))
            result = result.Replace("{TICKET}", ticketName ?? "", StringComparison.Ordinal);
        if (result.Contains("{PRICE}", StringComparison.Ordinal))
            result = result.Replace("{PRICE}", $"¥{price.ToString(CultureInfo.InvariantCulture)}", StringComparison.Ordinal);
        return NormalizeForWrapping(result);
    }

    private static string NormalizeForWrapping(string text)
    {
        // BreakStringAutomatic skips any page that already contains \n or \l (src/line_break.c:189-193, 440-450)
        // and places its break one character off after a double space (src/line_break.c:420-437).
        var sb = new StringBuilder(text.Length);
        bool previousWasSpace = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length && text[i + 1] is 'n' or 'l')
            {
                i++;
                c = ' ';
            }

            if (c == ' ')
            {
                if (previousWasSpace)
                    continue;
                previousWasSpace = true;
            }
            else
            {
                previousWasSpace = false;
            }

            sb.Append(c);
        }

        return sb.ToString();
    }
}
