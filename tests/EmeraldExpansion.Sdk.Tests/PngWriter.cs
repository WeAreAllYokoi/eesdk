using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Writes 8-bit RGBA PNG files for the asset tests (synthetic pictures; nothing from a ROM).</summary>
internal static class PngWriter
{
    public static byte[] Rgba(int width, int height, uint[] pixels)
    {
        using var raw = new MemoryStream();
        for (int y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (int x = 0; x < width; x++)
            {
                uint p = pixels[y * width + x];
                raw.Write([(byte)(p >> 16), (byte)(p >> 8), (byte)p, (byte)(p >> 24)]);
            }
        }

        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(raw.ToArray());
        }

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 6;
        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    private static void Chunk(Stream file, string type, byte[] body)
    {
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, body.Length);
        file.Write(length);
        byte[] typed = [.. Encoding.ASCII.GetBytes(type), .. body];
        file.Write(typed);
        uint c = 0xFFFFFFFFu;
        foreach (byte b in typed)
        {
            c ^= b;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
        }

        byte[] crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, c ^ 0xFFFFFFFFu);
        file.Write(crc);
    }
}
