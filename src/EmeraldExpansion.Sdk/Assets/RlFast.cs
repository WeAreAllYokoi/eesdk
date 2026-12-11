using System.Buffers.Binary;

namespace EmeraldExpansion.Sdk.Assets;

/// <summary>
/// The game's rlfast icon format: a frame count, a table of frame offsets and, for each frame, runs that copy halfwords
/// or write zeros (<see cref="Compress"/>, <see cref="Decompress"/>). Newer builds store their icons in it; older ones
/// store them raw (<see cref="AssetStorage.RlFast"/>).
/// </summary>
internal static class RlFast
{
    /// <summary>
    /// Compresses <paramref name="data"/> into an rlfast stream of <paramref name="frameSize"/>-byte frames: a copy run
    /// keeps a lone zero halfword between nonzero ones and ends at two zeros or 128 halfwords, and a zero run becomes its
    /// own block.
    /// </summary>
    /// <param name="data">The decoded bytes, a whole number of frames.</param>
    /// <param name="frameSize">A frame's decoded size: a multiple of 32, from 32 to 8192 bytes.</param>
    /// <returns>The stream, padded with zeros to a multiple of 4 bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="frameSize"/> is not a multiple of 32 from 32 to 8192, or
    /// <paramref name="data"/> is not 1 to 255 whole frames.</exception>
    /// <exception cref="InvalidOperationException">A frame starts at an offset a <c>u16</c> cannot hold.</exception>
    public static byte[] Compress(ReadOnlySpan<byte> data, int frameSize)
    {
        if (frameSize < 32 || frameSize > 8192 || frameSize % 32 != 0)
        {
            throw new ArgumentException("A frame is 32 to 8192 bytes in whole 32-byte tiles.", nameof(frameSize));
        }

        int frames = data.Length / frameSize;
        if (data.Length % frameSize != 0 || frames is < 1 or > 255)
        {
            throw new ArgumentException(
                $"The data is {data.Length} bytes, not 1 to 255 whole {frameSize}-byte frames.", nameof(data));
        }

        var frameData = new byte[frames][];
        int size = 2 + 2 * frames;
        for (int i = 0; i < frames; i++)
        {
            frameData[i] = CompressFrame(data.Slice(i * frameSize, frameSize));
            size += frameData[i].Length;
        }

        // The offset table starts at byte 2, so each frame's offset is where it starts counted from there
        var stream = new byte[(size + 3) & ~3];
        stream[0] = (byte)(frameSize / 32 - 1);
        stream[1] = (byte)frames;
        int at = 2 + 2 * frames;
        for (int i = 0; i < frames; i++)
        {
            if (at - 2 > ushort.MaxValue)
            {
                throw new InvalidOperationException($"Frame {i} starts at offset {at - 2}, which a u16 cannot hold.");
            }

            BinaryPrimitives.WriteUInt16LittleEndian(stream.AsSpan(2 + 2 * i), (ushort)(at - 2));
            frameData[i].CopyTo(stream.AsSpan(at));
            at += frameData[i].Length;
        }

        return stream;
    }

    /// <summary>Decodes every frame of an rlfast stream, joined; bytes after the last frame are ignored.</summary>
    /// <exception cref="InvalidDataException">The stream is truncated, a frame does not end exactly, or a block
    /// produces nothing.</exception>
    public static byte[] Decompress(ReadOnlySpan<byte> stream)
    {
        if (stream.Length < 2)
        {
            throw new InvalidDataException("The stream is shorter than its two-byte header.");
        }

        int frameSize = (stream[0] + 1) * 32;
        int frames = stream[1];
        if (frames == 0)
        {
            throw new InvalidDataException("The stream holds no frames.");
        }

        int first = 2 + 2 * frames;
        if (stream.Length < first)
        {
            throw new InvalidDataException($"The stream ends inside its {frames}-frame offset table.");
        }

        var output = new byte[frames * frameSize];
        for (int i = 0; i < frames; i++)
        {
            int offset = BinaryPrimitives.ReadUInt16LittleEndian(stream[(2 + 2 * i)..]);
            int start = 2 + offset;
            if (start < first || start > stream.Length)
            {
                throw new InvalidDataException($"Frame {i} starts at byte {start}, outside the stream's frames.");
            }

            DecodeFrame(stream, start, output.AsSpan(i * frameSize, frameSize), i);
        }

        return output;
    }

    /// <summary>
    /// An upper bound on a stream of this decoded and frame size whose blocks each produce at least one halfword, as the
    /// game's tool's and <see cref="Compress"/>'s do, to size a read from ROM: a block adds a two-byte header, so a frame
    /// takes at most twice its size, plus the header, the offset table and the padding.
    /// </summary>
    public static int MaxCompressedSize(int decodedSize, int frameSize)
    {
        int frames = decodedSize / frameSize;
        return 2 + 2 * frames + 2 * decodedSize + 3;
    }

    private static byte[] CompressFrame(ReadOnlySpan<byte> frame)
    {
        var output = new List<byte>(frame.Length + 2);
        int at = 0;
        while (at < frame.Length)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(frame[at..]) == 0)
            {
                int halfwords = 0;
                while (at + 2 * halfwords < frame.Length && halfwords < 0x7FFF
                    && BinaryPrimitives.ReadUInt16LittleEndian(frame[(at + 2 * halfwords)..]) == 0)
                {
                    halfwords++;
                }

                Write16(output, (ushort)(halfwords << 1));
                at += halfwords * 2;
            }
            else
            {
                int start = at;
                int halfwords = 0;
                while (halfwords < 128 && at + 2 <= frame.Length)
                {
                    ushort value = BinaryPrimitives.ReadUInt16LittleEndian(frame[at..]);
                    // A single zero may join the copy; two zeros start a zero run instead
                    bool singleZero = value == 0 && at + 4 <= frame.Length
                        && BinaryPrimitives.ReadUInt16LittleEndian(frame[(at + 2)..]) != 0;
                    if (value == 0 && !singleZero)
                    {
                        break;
                    }

                    at += 2;
                    halfwords++;
                }

                // A copy block: bit 0 set, the halfword count minus one in bits 9-15, no zero run after the data
                Write16(output, (ushort)(1 | ((halfwords - 1) << 9)));
                output.AddRange(frame.Slice(start, halfwords * 2).ToArray());
            }
        }

        return [.. output];
    }

    private static void DecodeFrame(ReadOnlySpan<byte> stream, int start, Span<byte> frame, int index)
    {
        int at = start;
        int written = 0;
        while (written < frame.Length)
        {
            if (stream.Length - at < 2)
            {
                throw new InvalidDataException($"Frame {index} ends after {written} of its {frame.Length} bytes.");
            }

            ushort h = BinaryPrimitives.ReadUInt16LittleEndian(stream[at..]);
            at += 2;
            bool copy = (h & 1) != 0;
            int copied = copy ? (h >> 9) + 1 : 0;
            int zeros = copy ? (h >> 1) & 0xFF : h >> 1;
            int produced = (copied + zeros) * 2;
            if (produced == 0)
            {
                throw new InvalidDataException($"Frame {index} has a block that produces no bytes.");
            }

            if (produced > frame.Length - written)
            {
                throw new InvalidDataException(
                    $"Frame {index}'s block produces {produced} bytes with {frame.Length - written} left; "
                    + "a frame must end exactly.");
            }

            if (stream.Length - at < copied * 2)
            {
                throw new InvalidDataException($"Frame {index} ends inside the {copied * 2} bytes its block copies.");
            }

            stream.Slice(at, copied * 2).CopyTo(frame[written..]);
            at += copied * 2;
            frame.Slice(written + copied * 2, zeros * 2).Clear();
            written += produced;
        }
    }

    private static void Write16(List<byte> output, ushort value)
    {
        output.Add((byte)value);
        output.Add((byte)(value >> 8));
    }
}
