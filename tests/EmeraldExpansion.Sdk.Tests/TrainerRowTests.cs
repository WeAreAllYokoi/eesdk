using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class TrainerRowTests
{
    // Places data at successive addresses and keeps it, so the test can read what a row points at.
    private sealed class Context : IRowContext
    {
        private uint _next = 0x0E001000;
        public GameApiDescriptor Descriptor { get; } = TestDescriptors.Edited(_ => { });
        public Dictionary<uint, byte[]> Placed { get; } = [];
        public string ModId => "trainer-rows";
        public uint Resolve(string kind, ContentRef reference) => throw new NotSupportedException();
        public byte[] ReadRow(string kind, ContentRef row) => throw new NotSupportedException();
        public byte[] EncodeText(string text) => throw new NotSupportedException();
        public uint Place(ReadOnlySpan<byte> data, int alignment)
        {
            uint address = _next;
            Placed[address] = data.ToArray();
            _next += (uint)((data.Length + 3) & ~3);
            return address;
        }
    }

    private static long Read(StructLayout layout, ReadOnlySpan<byte> row, string field)
    {
        Assert.True(layout.TryGetField(field, out var f), field);
        ulong raw = 0;
        for (int i = 0; i < f.Size; i++)
        {
            raw |= (ulong)row[f.Offset + i] << (8 * i);
        }

        return f.IsBitField ? (long)((raw >> f.BitShift) & ((1UL << f.BitCount) - 1)) : (long)raw;
    }

    [Fact]
    public void APoolSendsOutItsOwnCountAndMembersCarryIvsEvsAndTagsInTheGamesOrder()
    {
        var context = new Context();
        var trainer = context.Descriptor.Struct("Trainer");
        var member = context.Descriptor.Struct("TrainerMon");
        var row = new byte[trainer.Size];

        new RowWriter(trainer, row, context).PartyPool(1,
        [
            m => m.Ivs(hp: 31, attack: 30, defense: 29, speed: 28, spAttack: 27, spDefense: 26)
                  .Evs(hp: 1, attack: 2, defense: 3, speed: 4, spAttack: 5, spDefense: 6)
                  .Tags(PoolTag.Lead | PoolTag.WeatherSetter),
            m => m.Tags(PoolTag.Ace),
        ], PoolRuleset.WeatherSingles, PoolPick.Lowest, PoolPrune.RandomTag);

        // Writing the list set partySize to 2; the pool sets it back to how many are sent out
        Assert.Equal((2L, 1L), (Read(trainer, row, "poolSize"), Read(trainer, row, "partySize")));
        Assert.Equal((2L, 1L, 2L), (Read(trainer, row, "poolRuleIndex"), Read(trainer, row, "poolPickIndex"), Read(trainer, row, "poolPruneIndex")));

        byte[] party = context.Placed[(uint)Read(trainer, row, "party")];
        var first = party.AsSpan(0, member.Size);
        var second = party.AsSpan(member.Size, member.Size);
        // TRAINER_PARTY_IVS(31, 30, 29, 28, 27, 26): 5 bits each, HP first
        Assert.Equal(31 | 30 << 5 | 29 << 10 | 28 << 15 | 27 << 20 | 26 << 25, Read(member, first, "iv"));
        // TRAINER_PARTY_EVS(1, 2, 3, 4, 5, 6) stores Speed last: {hp, atk, def, spatk, spdef, speed}
        Assert.Equal(new byte[] { 1, 2, 3, 5, 6, 4 }, context.Placed[(uint)Read(member, first, "ev")]);
        Assert.Equal(1L | 4L, Read(member, first, "tags"));
        Assert.Equal(2L, Read(member, second, "tags"));
        Assert.Equal(0L, Read(member, second, "ev")); // no EVs given: the game uses none
    }

    [Fact]
    public void OutOfRangeValuesAndPoolsAreRefused()
    {
        var context = new Context();
        var trainer = new RowWriter(context.Descriptor.Struct("Trainer"), new byte[context.Descriptor.Struct("Trainer").Size], context);
        var member = new RowWriter(context.Descriptor.Struct("TrainerMon"), new byte[context.Descriptor.Struct("TrainerMon").Size], context);
        Assert.Throws<ArgumentOutOfRangeException>(() => member.Ivs(32, 0, 0, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => member.Evs(0, 0, 0, 256, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => trainer.PartyPool(3, [m => { }, m => { }]));
        Assert.Throws<ArgumentOutOfRangeException>(() => trainer.PartyPool(0, [m => { }]));
        Assert.Empty(context.Placed); // nothing was placed for refused calls
    }
}
