using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Game fixes without a feature test of their own: EE_R38_VERIFY_FEATURE=field/fixes.
    private static void VerifyGameFixes(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        uint Species(string name) => (uint)game.Ids.Species[name];
        uint Move(string name) => (uint)game.Ids.Moves[name];
        uint SpeciesOf(uint mon) => scene.Call("GetMonData2", mon, scene.Named("MON_DATA_SPECIES"));

        // Keldeo's form follows Secret Sword (FORM_CHANGE_MOVE, upstream a TODO that never triggered). Learning it
        // outside a battle gives the Resolute form; replacing it gives the Ordinary form back.
        scene.GiveMon("SPECIES_KELDEO_ORDINARY", 50, "MOVE_TACKLE", "MOVE_SURF", "MOVE_LEER", "MOVE_BUBBLE"); // four moves, none Secret Sword
        uint keldeo = scene.PartyMon((int)scene.Call("CalculatePlayerPartyCount") - 1);
        Assert.Equal(Species("SPECIES_KELDEO_ORDINARY"), SpeciesOf(keldeo));
        scene.Call("SetMonMoveSlot", keldeo, Move("MOVE_SECRET_SWORD"), 1);
        uint afterLearning = SpeciesOf(keldeo);
        Assert.Equal(Species("SPECIES_KELDEO_RESOLUTE"), afterLearning);
        scene.Call("SetMonMoveSlot", keldeo, Move("MOVE_SURF"), 1);
        uint afterForgetting = SpeciesOf(keldeo);
        Assert.Equal(Species("SPECIES_KELDEO_ORDINARY"), afterForgetting);
        // A species without move forms is untouched
        scene.GiveMon("SPECIES_PIKACHU", 10, "MOVE_TACKLE");
        uint pikachu = scene.PartyMon((int)scene.Call("CalculatePlayerPartyCount") - 1);
        scene.Call("SetMonMoveSlot", pikachu, Move("MOVE_SECRET_SWORD"), 1);
        Assert.Equal(Species("SPECIES_PIKACHU"), SpeciesOf(pikachu));
        cases.Add(new { fix = "0091 move form change", keldeo = new { afterLearning, afterForgetting }, unaffected = "SPECIES_PIKACHU" });

        // Drawing the name box without a window (WINDOW_NONE, as a suppressed box or a failed AddWindow leaves it)
        // returns instead of drawing through gWindows[WINDOW_NONE]
        scene.Call("DrawNamebox", 0xFF, 0, 1); // WINDOW_NONE (include/window.h), which the descriptor does not export
        cases.Add(new { fix = "0087 name box without a window", drawNameboxWindowNone = "returned" });
    }
}
