using System.Buffers.Binary;
using EmeraldExpansion.Sdk.Assets;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The rlfast icon format: a hand-built stream decodes the way the game reads it, the encoder round-trips the shapes it
/// meets, and a malformed stream is refused rather than read past.
/// </summary>
public sealed class RlFastTests
{
    [Fact]
    public void AHandWrittenStreamDecodesToItsBlocks()
    {
        byte[] stream =
        [
            0x00, 0x01,             // 32-byte frames, one frame
            0x02, 0x00,             // the frame starts at byte 4, counted from byte 2
            0x01, 0x0E,             // copy 8 halfwords
            0x22, 0x11, 0x22, 0x11, 0x22, 0x11, 0x22, 0x11,
            0x22, 0x11, 0x22, 0x11, 0x22, 0x11, 0x22, 0x11,
            0x10, 0x00,             // then 8 zero halfwords
        ];
        byte[] expected =
        [
            0x22, 0x11, 0x22, 0x11, 0x22, 0x11, 0x22, 0x11,
            0x22, 0x11, 0x22, 0x11, 0x22, 0x11, 0x22, 0x11,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        ];

        Assert.Equal(expected, RlFast.Decompress(stream));

        // The same frame as one copy block that trails 8 zero halfwords
        byte[] withTail =
        [
            0x00, 0x01,
            0x02, 0x00,
            0x11, 0x0E,             // copy 8 halfwords, then 8 zero halfwords
            0x22, 0x11, 0x22, 0x11, 0x22, 0x11, 0x22, 0x11,
            0x22, 0x11, 0x22, 0x11, 0x22, 0x11, 0x22, 0x11,
        ];

        Assert.Equal(expected, RlFast.Decompress(withTail));
    }

    [Fact]
    public void RoundTripsTheShapesTheEncoderMeets()
    {
        const int frameSize = 512;
        RoundTrip(new byte[1024], frameSize);

        RoundTrip([.. Enumerable.Repeat((byte)0x11, 1024)], frameSize);

        // A lone zero between nonzeros stays inside one copy run
        byte[] alternating = new byte[1024];
        for (int i = 0; i < alternating.Length; i += 4)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(alternating.AsSpan(i), 0x1234);
        }

        RoundTrip(alternating, frameSize);

        // Copy runs longer than the 128 halfwords a block holds
        byte[] longCopy = new byte[1024];
        for (int i = 0; i < longCopy.Length; i += 2)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(longCopy.AsSpan(i), (ushort)(i + 1));
        }

        RoundTrip(longCopy, frameSize);

        // A zero run longer than the 255 halfwords a copy block can trail
        byte[] longZero = new byte[8192];
        for (int i = 1200; i < longZero.Length; i += 2)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(longZero.AsSpan(i), (ushort)(i | 1));
        }

        RoundTrip(longZero, 8192);
    }

    [Fact]
    public void RoundTripsRandomDataWithManyZeros()
    {
        var random = new Random(1234);
        byte[] data = new byte[512 * 40];
        for (int i = 0; i < data.Length; i += 2)
        {
            if (random.Next(4) == 0)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i), (ushort)random.Next(1, 65536));
            }
        }

        RoundTrip(data, 512);
    }

    [Fact]
    public void MalformedStreamsThrow()
    {
        byte[][] malformed =
        [
            [],                                     // no header
            [0x00],                                 // half a header
            [0x00, 0x01],                           // no offset table
            [0x00, 0x02, 0x02, 0x00],               // two frames, one offset
            [0x00, 0x00],                           // no frames
            [0x00, 0x01, 0x00, 0x00],               // the offset points into the table
            [0x00, 0x01, 0x05, 0x00],               // the offset points past the stream
            [0x00, 0x01, 0x02, 0x00],               // the frame has no block
            [0x00, 0x01, 0x02, 0x00, 0x01],         // half a block header
            [0x00, 0x01, 0x02, 0x00, 0x00, 0x00],   // a block that produces nothing
            [0x00, 0x01, 0x02, 0x00, 0x01, 0x00],   // a copy block's halfword is missing
            [0x00, 0x01, 0x02, 0x00, 0x01, 0x20],   // 17 halfwords into a 16-halfword frame
        ];

        foreach (byte[] stream in malformed)
        {
            Assert.Throws<InvalidDataException>(() => RlFast.Decompress(stream));
        }
    }

    [Fact]
    public void BytesAfterTheLastFrameAreIgnored()
    {
        byte[] data = [.. Enumerable.Range(0, 1024).Select(i => (byte)(i % 251))];
        byte[] stream = [.. RlFast.Compress(data, 512), 0xDE, 0xAD, 0xBE, 0xEF, 0x00];

        Assert.Equal(data, RlFast.Decompress(stream));
    }

    [Fact]
    public void InvalidCompressInputsAreRefused()
    {
        Assert.Throws<ArgumentException>(() => RlFast.Compress(new byte[32], 0));
        Assert.Throws<ArgumentException>(() => RlFast.Compress(new byte[32], 31));
        Assert.Throws<ArgumentException>(() => RlFast.Compress(new byte[32], 8224));
        Assert.Throws<ArgumentException>(() => RlFast.Compress(new byte[33], 32));
        Assert.Throws<ArgumentException>(() => RlFast.Compress([], 32));
        Assert.Throws<ArgumentException>(() => RlFast.Compress(new byte[32 * 256], 32));
    }

    [Fact]
    public void AFrameOffsetThatDoesNotFitIsRefused()
    {
        // Nine frames of uncompressible bytes put the last frame's offset past 0xFFFF
        byte[] data = [.. Enumerable.Repeat((byte)0x01, 9 * 8192)];

        Assert.Throws<InvalidOperationException>(() => RlFast.Compress(data, 8192));
    }

    [Fact]
    public void MaxCompressedSizeCoversEveryStreamTheEncoderProduces()
    {
        foreach (int frameSize in new[] { 32, 512, 8192 })
        {
            foreach (int frames in new[] { 1, 2, 7 })
            {
                int decodedSize = frameSize * frames;
                foreach (byte[] data in WorstCases(decodedSize))
                {
                    byte[] stream = RlFast.Compress(data, frameSize);
                    Assert.True(stream.Length <= RlFast.MaxCompressedSize(decodedSize, frameSize),
                        $"{stream.Length} bytes for {decodedSize} in {frames} frames of {frameSize}");
                }
            }
        }
    }

    private static void RoundTrip(byte[] data, int frameSize)
    {
        byte[] stream = RlFast.Compress(data, frameSize);
        Assert.Equal(0, stream.Length % 4);
        Assert.Equal(data, RlFast.Decompress(stream));
    }

    private static IEnumerable<byte[]> WorstCases(int size)
    {
        yield return new byte[size];
        yield return Enumerable.Repeat((byte)0x01, size).ToArray();

        // A nonzero halfword after two zeros: each copy block holds one halfword, so headers dominate
        var pattern = new byte[size];
        for (int i = 0; i < size; i += 2)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(pattern.AsSpan(i), (ushort)((i / 2) % 3 == 0 ? 1 : 0));
        }

        yield return pattern;
    }
}
