using ADMG101.GameState;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Hyper Training and evolution counters (the Expansion's substruct-1 bits) read and written through build 46's state layout (the eight keys the derive step confirms against the build descriptor).</summary>
public sealed class PokemonSubstructTests
{
    private static StateLayout R46()
    {
        using var stream = typeof(ExpansionSdk).Assembly.GetManifestResourceStream("EmeraldExpansion.Sdk.StateLayouts." + Target.GameId + ".json")
            ?? throw new InvalidOperationException("Build 46's state layout is not embedded.");
        return StateLayout.Parse(stream);
    }

    [Fact]
    public void HyperTrainingAndEvolutionCountersRoundTripThroughTheStoredRecord()
    {
        var layout = R46();
        // A native-save build keeps the substructs unencrypted at fixed offsets; an all-zero record has a valid checksum
        var record = PokemonRecord.Decode(layout, new byte[layout["pokemon"]]);
        Assert.True(record.ChecksumValid);
        record.SetMove(0, 33, 35);
        record.SetEvolutionTracker(1, 3);
        record = PokemonRecord.Decode(layout, record.Encode());
        Assert.Equal([false, false, false, false, false, false], Enumerable.Range(0, 6).Select(record.HyperTrained));
        Assert.Equal((0, 3), (record.EvolutionTracker(0), record.EvolutionTracker(1)));

        record.SetHyperTrained(1, true);
        record.SetHyperTrained(5, true);
        record.SetEvolutionTracker(0, 31);
        var again = PokemonRecord.Decode(layout, record.Encode());

        Assert.True(again.ChecksumValid);
        Assert.Equal([false, true, false, false, false, true], Enumerable.Range(0, 6).Select(again.HyperTrained));
        Assert.Equal((31, 3), (again.EvolutionTracker(0), again.EvolutionTracker(1)));
        // The neighbours sharing their storage keep their values: the move and its PP
        Assert.Equal((33, 35), (again.Move(0), again.Pp(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => again.SetEvolutionTracker(1, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() => again.HyperTrained(6));
    }

    [Fact]
    public void AMetLocationAModAddedReadsBackWhole()
    {
        var layout = R46();
        Assert.True(layout.IsNativeSave);
        var record = PokemonRecord.Decode(layout, new byte[layout["pokemon"]]);
        // A section a mod added (FIRST_ADDED_MAPSEC is 0x100), set as PokemonFactory sets it
        typeof(PokemonRecord).GetMethod("SetMetLocation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(record, [0x123]);
        Assert.Equal(0x123, PokemonRecord.Decode(layout, record.Encode()).MetLocation);
    }

    [Fact]
    public void ANameLongerThanItsFieldIsRefusedAndAFullLengthNameHasNoTerminator()
    {
        var text = R46().Text;
        Assert.Throws<ArgumentException>(() => text.Encode("TOOLONGNAME", 7, 10));   // fits the character limit, not the field
        byte[] full = text.Encode("SEVENCH", 7, 7);
        Assert.Equal(7, full.Length);
        Assert.DoesNotContain((byte)0xFF, full);
        Assert.Equal(0xFF, text.Encode("SIX", 7, 7)[3]);
    }
}
