using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace AshAndSilverGame.Tools;

public static class HairMaskGenerator
{
  private const byte MaskGrayValue = 220;

  public static void Generate(string inputPngPath, string outputPngPath)
  {
    byte[] raw = File.ReadAllBytes(inputPngPath);
    var (width, height, bitDepth, colorType, idatStream) = ReadPng(raw);

    if (bitDepth != 8 || colorType != 6)
      throw new InvalidOperationException($"Beklenen 8-bit RGBA PNG, gelen: colorType={colorType}, bitDepth={bitDepth}");

    byte[] rgba = DecompressIdat(idatStream, width, height);
    int stride = width * 4;

    for (int y = 0; y < height; y++)
    {
      int rowStart = y * (stride + 1) + 1;
      for (int x = 0; x < width; x++)
      {
        int p = rowStart + x * 4;
        byte alpha = rgba[p + 3];
        if (alpha == 0)
          continue;

        rgba[p] = MaskGrayValue;
        rgba[p + 1] = MaskGrayValue;
        rgba[p + 2] = MaskGrayValue;
      }
    }

    byte[] outPng = WriteRgbaPng(width, height, rgba);
    Directory.CreateDirectory(Path.GetDirectoryName(outputPngPath)!);
    File.WriteAllBytes(outputPngPath, outPng);
  }

  private static (int Width, int Height, byte BitDepth, byte ColorType, byte[] Idat) ReadPng(byte[] data)
  {
    int pos = 8;
    int width = 0, height = 0;
    byte bitDepth = 0, colorType = 0;
    using var idat = new MemoryStream();

    while (pos + 12 <= data.Length)
    {
      int length = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4));
      string type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
      int payloadStart = pos + 8;

      if (type == "IHDR")
      {
        width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(payloadStart, 4));
        height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(payloadStart + 4, 4));
        bitDepth = data[payloadStart + 8];
        colorType = data[payloadStart + 9];
      }
      else if (type == "IDAT")
      {
        idat.Write(data, payloadStart, length);
      }
      else if (type == "IEND")
      {
        break;
      }

      pos += 12 + length;
    }

    return (width, height, bitDepth, colorType, idat.ToArray());
  }

  private static byte[] DecompressIdat(byte[] idat, int width, int height)
  {
    using var input = new MemoryStream(idat);
    using var zlib = new ZLibStream(input, CompressionMode.Decompress);
    using var output = new MemoryStream();
    zlib.CopyTo(output);
    byte[] buf = output.ToArray();

    int stride = width * 4;
    byte[] unfiltered = new byte[height * (1 + stride)];

    for (int y = 0; y < height; y++)
    {
      int srcRow = y * (1 + stride);
      byte filter = buf[srcRow];
      int dstRow = y * (1 + stride);
      unfiltered[dstRow] = 0;

      for (int i = 0; i < stride; i++)
      {
        byte x = buf[srcRow + 1 + i];
        byte a = i >= 4 ? unfiltered[dstRow + 1 + i - 4] : (byte)0;
        byte b = y > 0 ? unfiltered[(y - 1) * (1 + stride) + 1 + i] : (byte)0;
        byte c = (y > 0 && i >= 4) ? unfiltered[(y - 1) * (1 + stride) + 1 + i - 4] : (byte)0;

        unfiltered[dstRow + 1 + i] = filter switch
        {
          0 => x,
          1 => (byte)(x + a),
          2 => (byte)(x + b),
          3 => (byte)(x + ((a + b) >> 1)),
          4 => (byte)(x + Paeth(a, b, c)),
          _ => throw new NotSupportedException($"PNG filter {filter} desteklenmiyor.")
        };
      }
    }

    return unfiltered;
  }

  private static byte Paeth(byte a, byte b, byte c)
  {
    int p = a + b - c;
    int pa = Math.Abs(p - a);
    int pb = Math.Abs(p - b);
    int pc = Math.Abs(p - c);
    if (pa <= pb && pa <= pc) return a;
    if (pb <= pc) return b;
    return c;
  }

  private static byte[] WriteRgbaPng(int width, int height, byte[] unfiltered)
  {
    using var compressed = new MemoryStream();
    using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
    {
      zlib.Write(unfiltered);
    }

    using var ms = new MemoryStream();
    ms.Write([(byte)137, 80, 78, 71, 13, 10, 26, 10]);

    Span<byte> ihdr = stackalloc byte[13];
    BinaryPrimitives.WriteInt32BigEndian(ihdr[..4], width);
    BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], height);
    ihdr[8] = 8;
    ihdr[9] = 6;
    WriteChunk(ms, "IHDR", ihdr);
    WriteChunk(ms, "IDAT", compressed.ToArray());
    WriteChunk(ms, "IEND", ReadOnlySpan<byte>.Empty);

    return ms.ToArray();
  }

  private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
  {
    Span<byte> lenBuf = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
    output.Write(lenBuf);

    byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
    output.Write(typeBytes);
    output.Write(data);

    uint crc = Crc32(typeBytes, data);
    Span<byte> crcBuf = stackalloc byte[4];
    BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
    output.Write(crcBuf);
  }

  private static uint Crc32(ReadOnlySpan<byte> typeBytes, ReadOnlySpan<byte> data)
  {
    uint crc = 0xFFFFFFFFu;
    foreach (byte b in typeBytes) crc = StepCrc(crc, b);
    foreach (byte b in data) crc = StepCrc(crc, b);
    return crc ^ 0xFFFFFFFFu;
  }

  private static uint StepCrc(uint crc, byte b)
  {
    crc ^= b;
    for (int i = 0; i < 8; i++)
      crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
    return crc;
  }
}