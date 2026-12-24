using System.Globalization;
using System.Text;

namespace EveryInvoice.Validation.Pdf;

/// <summary>Reads PDF objects from a byte array. Never reads outside the array.</summary>
internal sealed class PdfLexer
{
    private const int MaxDepth = 64;

    // What an object costs besides its bytes, because it takes far more memory than "1 " does.
    private const int ObjectCost = 16;
    private const int DictCost = 64;

    // Names of files, ids and keys are short. The rest of a longer string is read but not kept.
    private const int MaxString = 64 * 1024;

    private readonly PdfBudget _budget;
    private readonly byte[] _data;
    private readonly int _end;

    public PdfLexer(byte[] data, PdfBudget budget, int position = 0)
    {
        _budget = budget;
        _data = data;
        _end = data.Length;
        Position = Math.Max(0, position);
    }

    public int Position { get; set; }

    public static readonly object EndOfData = new();
    private static readonly PdfKeyword ArrayEnd = new("]");
    private static readonly PdfKeyword DictEnd = new(">>");

    public static string Latin1(byte[] data, int start, int count)
    {
        var chars = new char[count];
        for (var i = 0; i < count; i++) chars[i] = (char)data[start + i];
        return new string(chars);
    }

    public static bool IsSpace(byte b) => b is 0 or 9 or 10 or 12 or 13 or 32;

    private static bool IsDelimiter(byte b) =>
        b is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']'
          or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%';

    public void SkipSpace()
    {
        var start = Position;
        SkipSpaceAndComments();
        _budget.Charge(Position - start);
    }

    private void SkipSpaceAndComments()
    {
        while (Position < _end)
        {
            var b = _data[Position];
            if (IsSpace(b)) { Position++; continue; }
            if (b != '%') return;
            while (Position < _end && _data[Position] is not (10 or 13)) Position++;
        }
    }

    /// <summary>
    /// Reads one object. "12 0 R" becomes a <see cref="PdfRef"/>; words that are not PDF values
    /// come back as <see cref="PdfKeyword"/>.
    /// </summary>
    public object? ReadObject() => ReadObject(0);

    private object? ReadObject(int depth)
    {
        if (depth > MaxDepth) throw new PdfFormatException("PDF objects are nested too deeply.");
        SkipSpace();
        if (Position >= _end) return EndOfData;
        var start = Position;
        var value = ReadValue(depth);
        // Lists and dictionaries were charged item by item.
        _budget.Charge(value is PdfDict ? DictCost : value is List<object?> ? ObjectCost : Position - start + ObjectCost);
        return value;
    }

    private object? ReadValue(int depth)
    {
        var b = _data[Position];
        switch (b)
        {
            case (byte)'/':
                return ReadName();
            case (byte)'(':
                return ReadLiteralString();
            case (byte)'[':
                Position++;
                var list = new List<object?>();
                while (true)
                {
                    var item = ReadObject(depth + 1);
                    if (ReferenceEquals(item, ArrayEnd) || ReferenceEquals(item, EndOfData)) return list;
                    if (item is PdfKeyword) continue;
                    list.Add(item);
                }
            case (byte)']':
                Position++;
                return ArrayEnd;
            case (byte)'<':
                if (Position + 1 < _end && _data[Position + 1] == '<')
                {
                    Position += 2;
                    return ReadDict(depth);
                }
                return ReadHexString();
            case (byte)'>':
                if (Position + 1 < _end && _data[Position + 1] == '>') { Position += 2; return DictEnd; }
                Position++;
                return new PdfKeyword(">");
            case (byte)'{' or (byte)'}' or (byte)')':
                Position++;
                return new PdfKeyword(((char)b).ToString());
        }

        var start = Position;
        while (Position < _end && !IsSpace(_data[Position]) && !IsDelimiter(_data[Position])) Position++;
        var length = Position - start;
        if ((b >= '0' && b <= '9') || b is (byte)'+' or (byte)'-' or (byte)'.')
        {
            if (!TryNumber(start, length, out var number)) return new PdfKeyword(Latin1(_data, start, Math.Min(length, 32)));
            if (b >= '0' && b <= '9' && number <= int.MaxValue && number == Math.Floor(number)) return MaybeReference(number);
            return number;
        }
        var word = Latin1(_data, start, Math.Min(length, 64));
        return word switch
        {
            "true" => true,
            "false" => false,
            "null" => null,
            _ => new PdfKeyword(word),
        };
    }

    private bool TryNumber(int start, int length, out double value)
    {
        value = 0;
        return length <= 64 && double.TryParse(Latin1(_data, start, length),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    // Looks ahead for "gen R" after an integer, and leaves the position alone when it is
    // something else.
    private object MaybeReference(double number)
    {
        var p = Position;
        while (p < _end && IsSpace(_data[p])) p++;
        var genStart = p;
        while (p < _end && _data[p] >= '0' && _data[p] <= '9') p++;
        if (p == genStart || p - genStart > 5) return number;
        var gen = int.Parse(Latin1(_data, genStart, p - genStart), CultureInfo.InvariantCulture);
        var spaceStart = p;
        while (p < _end && IsSpace(_data[p])) p++;
        if (p == spaceStart || p >= _end || _data[p] != 'R') return number;
        if (p + 1 < _end && !IsSpace(_data[p + 1]) && !IsDelimiter(_data[p + 1])) return number;
        Position = p + 1;
        return new PdfRef((int)number, gen);
    }

    private PdfDict ReadDict(int depth)
    {
        var dict = new PdfDict();
        while (true)
        {
            var key = ReadObject(depth + 1);
            if (ReferenceEquals(key, DictEnd) || ReferenceEquals(key, EndOfData)) return dict;
            // These words mean the dictionary was never closed.
            if (key is PdfKeyword { Value: "endobj" or "stream" }) return dict;
            if (key is not PdfName name) continue;
            var value = ReadObject(depth + 1);
            if (ReferenceEquals(value, DictEnd) || ReferenceEquals(value, EndOfData)) return dict;
            if (value is PdfKeyword) continue;
            dict.Items[name.Value] = value;
        }
    }

    private PdfName ReadName()
    {
        Position++;
        var sb = new StringBuilder();
        while (Position < _end && !IsSpace(_data[Position]) && !IsDelimiter(_data[Position]))
        {
            var b = _data[Position];
            if (b == '#' && Position + 2 < _end && Hex(_data[Position + 1]) is var hi and >= 0
                && Hex(_data[Position + 2]) is var lo and >= 0)
            {
                sb.Append((char)(hi * 16 + lo));
                Position += 3;
                continue;
            }
            sb.Append((char)b);
            Position++;
        }
        return new PdfName(sb.ToString());
    }

    public static int Hex(byte b) => b switch
    {
        >= (byte)'0' and <= (byte)'9' => b - '0',
        >= (byte)'a' and <= (byte)'f' => b - 'a' + 10,
        >= (byte)'A' and <= (byte)'F' => b - 'A' + 10,
        _ => -1,
    };

    private PdfString ReadHexString()
    {
        Position++;
        var bytes = new List<byte>();
        var high = -1;
        while (Position < _end)
        {
            var b = _data[Position++];
            if (b == '>') break;
            var h = Hex(b);
            if (h < 0) continue;
            if (high < 0) { high = h; continue; }
            Add(bytes, (byte)(high * 16 + h));
            high = -1;
        }
        if (high >= 0) Add(bytes, (byte)(high * 16));
        return new PdfString(bytes.ToArray());
    }

    private PdfString ReadLiteralString()
    {
        Position++;
        var bytes = new List<byte>();
        var level = 1;
        while (Position < _end)
        {
            var b = _data[Position++];
            if (b == '(') level++;
            else if (b == ')' && --level == 0) break;
            else if (b == '\r')
            {
                if (Position < _end && _data[Position] == '\n') Position++;
                Add(bytes, (byte)'\n');
                continue;
            }
            else if (b == '\\')
            {
                if (Position >= _end) break;
                b = _data[Position++];
                switch (b)
                {
                    case (byte)'n': Add(bytes, 10); break;
                    case (byte)'r': Add(bytes, 13); break;
                    case (byte)'t': Add(bytes, 9); break;
                    case (byte)'b': Add(bytes, 8); break;
                    case (byte)'f': Add(bytes, 12); break;
                    case (byte)'\n': break;
                    case (byte)'\r':
                        if (Position < _end && _data[Position] == '\n') Position++;
                        break;
                    case >= (byte)'0' and <= (byte)'7':
                        var code = b - '0';
                        for (var i = 0; i < 2 && Position < _end && _data[Position] is >= (byte)'0' and <= (byte)'7'; i++)
                            code = code * 8 + (_data[Position++] - '0');
                        Add(bytes, (byte)code);
                        break;
                    default: Add(bytes, b); break;
                }
                continue;
            }
            Add(bytes, b);
        }
        return new PdfString(bytes.ToArray());
    }

    private static void Add(List<byte> bytes, byte b)
    {
        if (bytes.Count < MaxString) bytes.Add(b);
    }
}
