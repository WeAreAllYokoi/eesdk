using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const uint BallPoke = 1, PokeballCount = 28, BallRandom = PokeballCount + 1; // include/constants/pokeball.h:7,34,37

    // random-generation/random-moves-and-balls: BALL_RANDOM and MOVE_RANDOM_TEACHABLE through game.PokemonFactory, which hands the
    // template to the game's own CreateMonFromTemplate (ResolveBall -> GetRandomBall, ResolveMoves -> AssignRandomTeachableMove).
    // Neither sentinel is a measured constant yet, so both come from the pinned source; MOVE_RANDOM_TEACHABLE is checked against the
    // measured MOVES_COUNT_ALL. Seeded with the game's own SeedRng, so the sequence is the game's and repeats exactly.
    private static object VerifyRandomMovesAndBalls(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var h = new FrameHarness(game, context);
        uint randomTeachable = h.Named("MOVES_COUNT_ALL") + 1; // include/constants/moves.h:1018
        Relocations.Freeze();
        try
        {
            h.StartPrivateGame();
            var factory = game.PokemonFactory;
            uint[] Teachable(uint species)
            {
                uint list = h.Call("GetSpeciesTeachableLearnset", species);
                var moves = new List<uint>();
                for (uint at = list; ; at += 4) // enum Move is a 32-bit enum: rows until MOVE_UNAVAILABLE (0xFFFFFFFF, moves.h:1019)
                {
                    uint move = Memory.Read32(at);
                    if (move == 0xFFFFFFFF) break;
                    moves.Add(move);
                }
                return [.. moves];
            }

            // Poké Balls: 60 creations, every ball a real one (BALL_POKE..POKEBALL_COUNT-1), more than one kind drawn
            uint mudkip = (uint)game.Ids.Species["SPECIES_MUDKIP"];
            h.Call("SeedRng", 0x1234);
            List<int> balls = [.. Enumerable.Range(0, 60).Select(_ => factory.Create(context, new PokemonCreation { Species = mudkip, Level = 5, Ball = BallRandom }).Record.Ball)];
            Assert.All(balls, ball => Assert.InRange(ball, (int)BallPoke, (int)PokeballCount - 1));
            Assert.True(balls.Distinct().Count() >= 5, "few distinct balls: " + string.Join(",", balls));
            uint[] Direct(uint seed) { h.Call("SeedRng", seed); return [.. Enumerable.Range(0, 30).Select(_ => h.Call("GetRandomBall"))]; }
            uint[] directBalls = Direct(0x99);
            Assert.Equal(directBalls, Direct(0x99)); // GetRandomBall draws from the game's own RNG: the same seed, the same balls
            Assert.All(directBalls, ball => Assert.InRange(ball, BallPoke, PokeballCount - 1));
            int direct = (int)h.Call("GetRandomBall");
            Assert.InRange(direct, (int)BallPoke, (int)PokeballCount - 1);
            int fixedBall = factory.Create(context, new PokemonCreation { Species = mudkip, Level = 5, Ball = 4 }).Record.Ball;
            Assert.Equal(4, fixedBall); // an ordinary ball value (BALL_MASTER) is kept as given

            // Moves: four random teachable moves for Pikachu, distinct and all from its teachable learnset
            uint pikachu = (uint)game.Ids.Species["SPECIES_PIKACHU"];
            uint[] pikachuTeachable = Teachable(pikachu);
            Assert.True(pikachuTeachable.Length >= 4);
            var movesets = new List<int[]>();
            h.Call("SeedRng", 0x5678);
            for (int i = 0; i < 25; i++)
            {
                var made = factory.Create(context, new PokemonCreation { Species = pikachu, Level = 50, Moves = [randomTeachable, randomTeachable, randomTeachable, randomTeachable] });
                int[] moves = [.. Enumerable.Range(0, 4).Select(made.Record.Move)];
                Assert.Equal(4, moves.Distinct().Count());
                Assert.All(moves, move => Assert.Contains((uint)move, pikachuTeachable));
                movesets.Add(moves);
            }
            Assert.True(movesets.SelectMany(m => m).Distinct().Count() > 4, "the draws never varied");

            // A random slot next to fixed and default ones: the fixed move is kept and not drawn again
            uint thunderbolt = (uint)game.Ids.Moves["MOVE_THUNDERBOLT"];
            Assert.Contains(thunderbolt, pikachuTeachable);
            var mixed = factory.Create(context, new PokemonCreation { Species = pikachu, Level = 50, Moves = [thunderbolt, randomTeachable, randomTeachable, null] });
            int[] mixedMoves = [.. Enumerable.Range(0, 4).Select(mixed.Record.Move)];
            Assert.Equal(1, mixedMoves.Count(m => m == thunderbolt));
            Assert.Equal(4, mixedMoves.Distinct().Count());

            // Fewer teachable moves than slots (upstream rule, random_mon_generation.c:463-476): the extra slots stay empty
            uint wobbuffet = (uint)game.Ids.Species["SPECIES_WOBBUFFET"];
            uint[] wobbuffetTeachable = Teachable(wobbuffet);
            Assert.InRange(wobbuffetTeachable.Length, 1, 3);
            var few = factory.Create(context, new PokemonCreation { Species = wobbuffet, Level = 30, Moves = [randomTeachable, randomTeachable, randomTeachable, randomTeachable] });
            int[] fewMoves = [.. Enumerable.Range(0, 4).Select(few.Record.Move)];
            Assert.Equal(wobbuffetTeachable.Order().Select(m => (int)m), fewMoves.Where(m => m != 0).Order());
            Assert.Equal(4 - wobbuffetTeachable.Length, fewMoves.Count(m => m == 0));

            return new
            {
                ballRandom = BallRandom, moveRandomTeachable = randomTeachable, balls, directBall = direct,
                pikachuTeachable = pikachuTeachable.Length, pikachuMovesets = movesets.Take(5), mixedMoves,
                wobbuffetTeachable, wobbuffetMoves = fewMoves,
                boundary = "Sentinels taken from the pinned source (not measured constants); creation through the SDK factory and the game's CreateMonFromTemplate",
            };
        }
        finally { h.FreeAll(); }
    }
}
