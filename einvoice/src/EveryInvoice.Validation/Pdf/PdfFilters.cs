using System.IO.Compression;

namespace EveryInvoice.Validation.Pdf;

/// <summary>
/// How much work one PDF may cause. Everything that is read, searched or unpacked is charged here,
/// so a small file cannot keep the computer busy or fill its memory, whatever the trick is.
/// </summary>
internal sealed class PdfBudget
{
    private long _left;

    public PdfBudget(long units) => _left = units;

    /// <summary>What was charged so far.</summary>
    public long Used { get; private set; }

    /// <param name="units">About one per byte looked at or produced.</param>
    public void Charge(long units)
    {
        _left -= units;
        Used += units;
        if (_left < 0) throw new PdfLimitException("Reading this PDF takes far more work than its size explains, so it was stopped at the limit.");
    }
}

/// <summary>Stream decoders.</summary>
internal sealed class PdfFilters
{
    private PdfBudget _budget = null!;
    private long _room;

    private void Charge(long count)
    {
        _budget.Charge(count);
        _room -= count;
        if (_room < 0) throw new PdfLimitException("An embedded file in the PDF is larger than the size limit.");
    }

    /// <summary>Undoes one filter. It may produce at most <paramref name="limit"/> bytes.</summary>
    public byte[] Decode(byte[] data, string filter, PdfDict? parameters, Func<object?, object?> resolve, PdfBudget budget, long limit)
    {
        _budget = budget;
        _room = limit;
        switch (filter)
        {
            case "FlateDecode" or "Fl":
                return Predict(Inflate(data), parameters, resolve);
            case "LZWDecode" or "LZW":
                return Predict(Lzw(data, resolve(parameters?["EarlyChange"]) is not 0d), parameters, resolve);
            case "ASCIIHexDecode" or "AHx":
                return AsciiHex(data);
            case "ASCII85Decode" or "A85":
                return Ascii85(data);
            case "RunLengthDecode" or "RL":
                return RunLength(data);
            case "Crypt":
                return data; // Applied where the file is decrypted.
            default:
                throw new PdfFormatException("Unsupported PDF stream filter: " + filter);
        }
    }

    private byte[] Inflate(byte[] data)
    {
        // Skip the two zlib header bytes when they are there. Checksums are not verified, and a
        // damaged tail keeps what was readable, which is also what PDF viewers do.
        var hasHeader = data.Length >= 2 && (data[0] & 0x0F) == 8 && (data[0] * 256 + data[1]) % 31 == 0;
        var skip = hasHeader ? 2 : 0;
        using var output = new MemoryStream();
        using var source = new MemoryStream(data, skip, data.Length - skip);
        using var inflate = new DeflateStream(source, CompressionMode.Decompress);
        var buffer = new byte[16384];
        try
        {
            int read;
            while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                Charge(read);
                output.Write(buffer, 0, read);
            }
        }
        catch (InvalidDataException)
        {
            if (output.Length == 0) throw new PdfFormatException("A compressed PDF stream is damaged.");
        }
        return output.ToArray();
    }

    private byte[] Lzw(byte[] data, bool earlyChange)
    {
        using var output = new MemoryStream();
        var prefix = new int[4096];
        var suffix = new byte[4096];
        var lengths = new int[4096];
        for (var i = 0; i < 256; i++) { suffix[i] = (byte)i; prefix[i] = -1; lengths[i] = 1; }
        var next = 258;
        var width = 9;
        var previous = -1;
        int bits = 0, bitCount = 0;
        var early = earlyChange ? 1 : 0;
        var scratch = new byte[4096 + 2];
        foreach (var b in data)
        {
            bits = (bits << 8) | b;
            bitCount += 8;
            if (bitCount < width) continue;
            var code = (bits >> (bitCount - width)) & ((1 << width) - 1);
            bitCount -= width;
            bits &= (1 << bitCount) - 1;
            if (code == 257) break;
            if (code == 256) { next = 258; width = 9; previous = -1; continue; }
            int length;
            if (previous < 0)
            {
                if (code > 255) break;
                scratch[0] = (byte)code;
                length = 1;
            }
            else
            {
                if (code > next || (code == next && next >= 4096)) break;
                var walk = code < next ? code : previous;
                length = lengths[walk];
                for (var i = length - 1; i >= 0; i--) { scratch[i] = suffix[walk]; walk = prefix[walk]; }
                if (code == next) scratch[length++] = scratch[0];
                if (next < 4096)
                {
                    prefix[next] = previous;
                    suffix[next] = scratch[0];
                    lengths[next] = lengths[previous] + 1;
                    next++;
                }
            }
            Charge(length);
            output.Write(scratch, 0, length);
            previous = code;
            if (next + early >= 2048) width = 12;
            else if (next + early >= 1024) width = 11;
            else if (next + early >= 512) width = 10;
        }
        return output.ToArray();
    }

    private byte[] AsciiHex(byte[] data)
    {
        using var output = new MemoryStream();
        var high = -1;
        foreach (var b in data)
        {
            if (b == '>') break;
            var h = PdfLexer.Hex(b);
            if (h < 0) continue;
            if (high < 0) { high = h; continue; }
            Charge(1);
            output.WriteByte((byte)(high * 16 + h));
            high = -1;
        }
        if (high >= 0) output.WriteByte((byte)(high * 16));
        return output.ToArray();
    }

    private byte[] Ascii85(byte[] data)
    {
        using var output = new MemoryStream();
        uint value = 0;
        var count = 0;
        foreach (var b in data)
        {
            if (b == '~') break;
            if (b == 'z' && count == 0) { Emit(0, 4); continue; }
            if (b is < (byte)'!' or > (byte)'u') continue;
            value = unchecked(value * 85 + (uint)(b - '!'));
            if (++count < 5) continue;
            Emit(value, 4);
            value = 0;
            count = 0;
        }
        if (count > 1)
        {
            for (var i = count; i < 5; i++) value = unchecked(value * 85 + 84);
            Emit(value, count - 1);
        }
        return output.ToArray();

        void Emit(uint v, int bytes)
        {
            Charge(bytes);
            for (var i = 0; i < bytes; i++) output.WriteByte((byte)(v >> (24 - 8 * i)));
        }
    }

    private byte[] RunLength(byte[] data)
    {
        using var output = new MemoryStream();
        var i = 0;
        while (i < data.Length)
        {
            var n = data[i++];
            if (n == 128) break;
            if (n < 128)
            {
                var count = Math.Min(n + 1, data.Length - i);
                Charge(count);
                output.Write(data, i, count);
                i += count;
            }
            else if (i < data.Length)
            {
                Charge(257 - n);
                for (var k = 0; k < 257 - n; k++) output.WriteByte(data[i]);
                i++;
            }
        }
        return output.ToArray();
    }

    private byte[] Predict(byte[] data, PdfDict? parameters, Func<object?, object?> resolve)
    {
        int Number(string key, int fallback) =>
            resolve(parameters?[key]) is double d and >= 0 and <= 1_000_000 ? (int)d : fallback;

        var predictor = Number("Predictor", 1);
        if (predictor < 2) return data;
        var colors = Number("Colors", 1);
        var bitsPerComponent = Number("BitsPerComponent", 8);
        var columns = Number("Columns", 1);
        if (colors is < 1 or > 32 || bitsPerComponent is < 1 or > 16 || columns < 1)
            throw new PdfFormatException("Unusable predictor settings in a PDF stream.");
        var pixel = Math.Max(1, colors * bitsPerComponent / 8);
        var row = (int)Math.Min(((long)colors * bitsPerComponent * columns + 7) / 8, Math.Max(1, data.Length));

        if (predictor == 2)
        {
            if (bitsPerComponent != 8) throw new PdfFormatException("Unsupported TIFF predictor in a PDF stream.");
            for (var start = 0; start < data.Length; start += row)
                for (var i = start + pixel; i < Math.Min(start + row, data.Length); i++)
                    data[i] = (byte)(data[i] + data[i - pixel]);
            return data;
        }

        // Each row starts with a byte naming its filter, so the output is never larger.
        using var output = new MemoryStream(data.Length);
        var prior = new byte[row];
        var current = new byte[row];
        for (var p = 0; p < data.Length; p += row + 1)
        {
            var kind = data[p];
            var count = Math.Min(row, data.Length - p - 1);
            Array.Clear(current, 0, row);
            Buffer.BlockCopy(data, p + 1, current, 0, count);
            for (var i = 0; i < count; i++)
            {
                int left = i >= pixel ? current[i - pixel] : 0;
                int up = prior[i];
                int upLeft = i >= pixel ? prior[i - pixel] : 0;
                current[i] += kind switch
                {
                    1 => (byte)left,
                    2 => (byte)up,
                    3 => (byte)((left + up) / 2),
                    4 => (byte)Paeth(left, up, upLeft),
                    _ => 0,
                };
            }
            output.Write(current, 0, count);
            (prior, current) = (current, prior);
        }
        return output.ToArray();
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
