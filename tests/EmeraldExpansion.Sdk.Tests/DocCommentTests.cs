using System.Xml.Linq;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The SDK's XML documentation is what a mod author reads in the editor, so it must say what the code does. These read the
/// compiled documentation file (EmeraldExpansion.Sdk.xml) and, where a comment describes behaviour, check that behaviour too.
/// </summary>
public sealed class DocCommentTests
{
    private static readonly Lazy<XDocument> Docs = new(() => XDocument.Load(Path.Combine(AppContext.BaseDirectory, "EmeraldExpansion.Sdk.xml")));

    // The member's documentation as written, cref attributes included (T:System.InvalidOperationException)
    private static string Doc(string id) => Docs.Value.Descendants("member").Single(m => (string?)m.Attribute("name") == id).ToString();

    [Fact]
    public void SavingSaysTheHostRaisesSaveWrittenAfterTheNativeSave()
    {
        // NativeSave.SaveWritten is ModManager.RaiseSaveWritten, called after each commit and erase
        string saving = Doc("E:EmeraldExpansion.Sdk.GameEvents.Saving");
        Assert.DoesNotContain("tells you where the save file is", saving);
        Assert.Contains("SaveWritten", saving);
        Assert.DoesNotContain("is not raised", saving);
    }

    [Fact]
    public void MapEnteredSaysTheMapIsAMapIdOnBuild46()
    {
        string map = Doc("P:EmeraldExpansion.Sdk.MapEnteredContext.Map");
        Assert.Contains("<c>mapId</c> on build 46", map);
        Assert.Contains("P:EmeraldExpansion.Sdk.MapId.IsAdded", map);
    }

    [Fact]
    public void ExpansionGameNamesBothExceptionsABuildWithoutADescriptorGives()
    {
        string game = Doc("T:EmeraldExpansion.Sdk.ExpansionGame");
        Assert.Contains("T:System.NotSupportedException", game);
        Assert.Contains("T:System.InvalidOperationException", game);

        // What it says: Layout (and the RequireCapability features) throw NotSupportedException, features that check their
        // own requirements InvalidOperationException, both saying the build has no API descriptor
        FakeAccessors.Reset();
        try
        {
            ExpansionSdk.ResetForTests();
            ExpansionGame? attached = null;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod => attached = SdkTestHost.Attach(ModApiMod.For(mod), null, FakeGame.Game.Binding, isValidatedBuild: false));
            Assert.Empty(session.Errors);
            Assert.Contains("this build has no API descriptor", Assert.Throws<NotSupportedException>(() => attached!.Layout).Message);
            Assert.Contains("this build has no API descriptor", Assert.Throws<NotSupportedException>(() => attached!.Flags).Message);
            Assert.Contains("this build has no API descriptor", Assert.Throws<InvalidOperationException>(() => attached!.Apricorns).Message);
        }
        finally
        {
            ExpansionSdk.ResetForTests();
        }
    }

    [Fact]
    public void FlagAndVarIdsAreDocumentedAs32Bits()
    {
        Assert.Contains("0x10000", Doc("P:EmeraldExpansion.Sdk.FlagChangedContext.Id"));
        Assert.Contains("ADMG_SAVE_SECTION_EXTENDED_TRAINER_DEFEATS", Doc("F:EmeraldExpansion.Sdk.FlagVarKind.SavedExtended"));
    }
}
