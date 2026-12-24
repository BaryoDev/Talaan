using System.Security.Cryptography;
using System.Text;

namespace EveryInvoice.Validation.Pdf;

/// <summary>
/// The standard security handler with an empty user password: files that anyone can open but
/// whose permissions are restricted. RC4 and AES, revisions 2 to 6.
/// </summary>
internal sealed class PdfDecryption
{
    private enum Method { None, Rc4, Aes }

    private static readonly byte[] Padding =
    {
        0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
        0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A,
    };

    private readonly byte[] _key;
    private readonly bool _wholeKey; // From AES-256 on, one key serves all objects.
    private readonly Method _streams;
    private readonly Method _strings;
    private readonly Method _files;

    private PdfDecryption(byte[] key, bool wholeKey, Method streams, Method strings, Method files)
    {
        _key = key;
        _wholeKey = wholeKey;
        _streams = streams;
        _strings = strings;
        _files = files;
    }

    public static PdfDecryption Create(PdfDict encrypt, byte[] id, Func<object?, object?> resolve)
    {
        int Number(string key, int fallback) => resolve(encrypt[key]) is double d ? unchecked((int)(long)d) : fallback;
        byte[] Bytes(string key) => (resolve(encrypt[key]) as PdfString)?.Bytes ?? Array.Empty<byte>();

        if ((resolve(encrypt["Filter"]) as PdfName)?.Value != "Standard")
            throw new PdfFormatException("The PDF uses an encryption that this reader does not support.");
        var version = Number("V", 0);
        var revision = Number("R", 0);

        Method streams, strings, files;
        if (version is 1 or 2) streams = strings = files = Method.Rc4;
        else if (version is 4 or 5)
        {
            var filters = resolve(encrypt["CF"]) as PdfDict;
            Method Find(string key, Method fallback)
            {
                if (resolve(encrypt[key]) is not PdfName name) return fallback;
                if (name.Value == "Identity") return Method.None;
                return (resolve((resolve(filters?[name.Value]) as PdfDict)?["CFM"]) as PdfName)?.Value switch
                {
                    "V2" => Method.Rc4,
                    "AESV2" or "AESV3" => Method.Aes,
                    _ => Method.None,
                };
            }
            streams = Find("StmF", Method.None);
            strings = Find("StrF", Method.None);
            files = Find("EFF", streams);
        }
        else throw new PdfFormatException("The PDF uses an encryption that this reader does not support.");

        var key = revision >= 5
            ? KeyFromHash(Bytes("U"), Bytes("UE"), revision)
            : KeyFromPadding(Bytes("O"), Bytes("U"), Number("P", 0), id, revision,
                version == 1 ? 5 : Math.Min(16, Math.Max(5, (version == 4 ? 128 : Number("Length", 40)) / 8)),
                resolve(encrypt["EncryptMetadata"]) is not false);
        return new PdfDecryption(key, revision >= 5, streams, strings, files);
    }

    private static Exception PasswordNeeded() => new PdfFormatException("The PDF is protected with a password.");

    private static byte[] KeyFromPadding(byte[] o, byte[] u, int permissions, byte[] id, int revision, int length, bool metadata)
    {
        var input = new List<byte>(Padding);
        input.AddRange(o.Take(32));
        for (var i = 0; i < 4; i++) input.Add((byte)(permissions >> (8 * i)));
        input.AddRange(id);
        if (revision >= 4 && !metadata) input.AddRange(new byte[] { 255, 255, 255, 255 });
        var hash = Md5(input.ToArray());
        if (revision >= 3)
            for (var i = 0; i < 50; i++) hash = Md5(hash.Take(length).ToArray());
        var key = hash.Take(length).ToArray();

        // Compare with the stored value, so a wrong password gives a clear message.
        byte[] expected;
        if (revision == 2) expected = Rc4(key, Padding);
        else
        {
            expected = Rc4(key, Md5(Padding.Concat(id).ToArray()));
            for (var i = 1; i <= 19; i++) expected = Rc4(key.Select(b => (byte)(b ^ i)).ToArray(), expected);
        }
        if (!expected.SequenceEqual(u.Take(expected.Length))) throw PasswordNeeded();
        return key;
    }

    private static byte[] KeyFromHash(byte[] u, byte[] ue, int revision)
    {
        if (u.Length < 48 || ue.Length < 32) throw PasswordNeeded();
        byte[] Slice(int start, int count) => u.Skip(start).Take(count).ToArray();
        if (!Hash(Slice(32, 8), revision).SequenceEqual(Slice(0, 32))) throw PasswordNeeded();
        return Aes(Hash(Slice(40, 8), revision), new byte[16], ue.Take(32).ToArray(), false, PaddingMode.None);
    }

    // Algorithm 2.B of ISO 32000-2, for the empty password.
    private static byte[] Hash(byte[] salt, int revision)
    {
        using var sha256 = SHA256.Create();
        var k = sha256.ComputeHash(salt);
        if (revision < 6) return k;
        using var sha384 = SHA384.Create();
        using var sha512 = SHA512.Create();
        for (var round = 0; ; round++)
        {
            var block = new byte[k.Length * 64];
            for (var i = 0; i < 64; i++) Buffer.BlockCopy(k, 0, block, i * k.Length, k.Length);
            var e = Aes(k.Take(16).ToArray(), k.Skip(16).Take(16).ToArray(), block, true, PaddingMode.None);
            var remainder = e.Take(16).Sum(b => b) % 3;
            k = remainder == 0 ? sha256.ComputeHash(e) : remainder == 1 ? sha384.ComputeHash(e) : sha512.ComputeHash(e);
            if (round >= 63 && e[e.Length - 1] <= round - 32) return k.Take(32).ToArray();
        }
    }

    public byte[] DecryptStream(byte[] data, int number, int generation, bool embeddedFile) =>
        Decrypt(data, number, generation, embeddedFile ? _files : _streams);

    public object? DecryptStrings(object? value, int number, int generation)
    {
        if (_strings == Method.None) return value;
        switch (value)
        {
            case PdfString s:
                try
                {
                    return new PdfString(Decrypt(s.Bytes, number, generation, _strings));
                }
                catch (PdfFormatException)
                {
                    return s;
                }
            case List<object?> list:
                for (var i = 0; i < list.Count; i++) list[i] = DecryptStrings(list[i], number, generation);
                return list;
            case PdfDict dict:
                foreach (var key in dict.Items.Keys.ToList()) dict.Items[key] = DecryptStrings(dict.Items[key], number, generation);
                return dict;
            case PdfStream stream:
                DecryptStrings(stream.Dict, number, generation);
                return stream;
            default:
                return value;
        }
    }

    private byte[] Decrypt(byte[] data, int number, int generation, Method method)
    {
        if (method == Method.None || data.Length == 0) return data;
        var key = _key;
        if (!_wholeKey)
        {
            var input = new List<byte>(_key)
            {
                (byte)number, (byte)(number >> 8), (byte)(number >> 16), (byte)generation, (byte)(generation >> 8),
            };
            if (method == Method.Aes) input.AddRange(new byte[] { 0x73, 0x41, 0x6C, 0x54 });
            key = Md5(input.ToArray()).Take(Math.Min(_key.Length + 5, 16)).ToArray();
        }
        if (method == Method.Rc4) return Rc4(key, data);
        if (data.Length < 32 || data.Length % 16 != 0) throw new PdfFormatException("An encrypted PDF stream is damaged.");
        return Aes(key, data.Take(16).ToArray(), data.Skip(16).ToArray(), false, PaddingMode.PKCS7);
    }

    private static byte[] Aes(byte[] key, byte[] iv, byte[] data, bool encrypt, PaddingMode padding)
    {
        try
        {
            using var aes = System.Security.Cryptography.Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = padding;
            using var transform = encrypt ? aes.CreateEncryptor(key, iv) : aes.CreateDecryptor(key, iv);
            return transform.TransformFinalBlock(data, 0, data.Length);
        }
        catch (CryptographicException)
        {
            throw new PdfFormatException("An encrypted PDF stream is damaged.");
        }
        catch (PlatformNotSupportedException)
        {
            throw new PdfFormatException("The PDF is encrypted with AES, which is not available on this platform.");
        }
    }

    // PDF prescribes MD5 and RC4 here; they protect nothing in this library.
    private static byte[] Md5(byte[] data)
    {
        using var md5 = MD5.Create();
        return md5.ComputeHash(data);
    }

    private static byte[] Rc4(byte[] key, byte[] data)
    {
        var s = new byte[256];
        for (var i = 0; i < 256; i++) s[i] = (byte)i;
        for (int i = 0, j = 0; i < 256; i++)
        {
            j = (j + s[i] + key[i % key.Length]) & 255;
            (s[i], s[j]) = (s[j], s[i]);
        }
        var result = new byte[data.Length];
        for (int n = 0, i = 0, j = 0; n < data.Length; n++)
        {
            i = (i + 1) & 255;
            j = (j + s[i]) & 255;
            (s[i], s[j]) = (s[j], s[i]);
            result[n] = (byte)(data[n] ^ s[(s[i] + s[j]) & 255]);
        }
        return result;
    }
}
