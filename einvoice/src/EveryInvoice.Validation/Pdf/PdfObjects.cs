namespace EveryInvoice.Validation.Pdf;

// The handful of PDF object types needed to reach an embedded file. Numbers are double,
// booleans are bool, null is null and arrays are List<object?>.

internal sealed class PdfName
{
    public PdfName(string value) => Value = value;
    public string Value { get; }
}

internal sealed class PdfString
{
    public PdfString(byte[] bytes) => Bytes = bytes;
    public byte[] Bytes { get; }

    /// <summary>Text string value: UTF-16 or UTF-8 with a byte order mark, else Latin-1.</summary>
    public string ToText()
    {
        var b = Bytes;
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF)
            return System.Text.Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
            return System.Text.Encoding.Unicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
            return System.Text.Encoding.UTF8.GetString(b, 3, b.Length - 3);
        return PdfLexer.Latin1(b, 0, b.Length);
    }
}

internal sealed class PdfRef
{
    public PdfRef(int number, int generation) { Number = number; Generation = generation; }
    public int Number { get; }
    public int Generation { get; }
}

internal sealed class PdfDict
{
    public Dictionary<string, object?> Items { get; } = new(StringComparer.Ordinal);
    public object? this[string key] => Items.TryGetValue(key, out var v) ? v : null;
}

internal sealed class PdfStream
{
    public PdfStream(PdfDict dict, int start, int number, int generation)
    {
        Dict = dict;
        Start = start;
        Number = number;
        Generation = generation;
    }

    public PdfDict Dict { get; }

    /// <summary>Offset of the first data byte in the file.</summary>
    public int Start { get; }
    public int Number { get; }
    public int Generation { get; }
}

/// <summary>A bare word such as obj, endobj, stream or xref.</summary>
internal sealed class PdfKeyword
{
    public PdfKeyword(string value) => Value = value;
    public string Value { get; }
}

/// <summary>Raised when a PDF cannot be read or breaks one of the size limits.</summary>
internal class PdfFormatException : Exception
{
    public PdfFormatException(string message) : base(message) { }
}

/// <summary>A size or work limit was reached. Reading other parts of the file does not help then.</summary>
internal sealed class PdfLimitException : PdfFormatException
{
    public PdfLimitException(string message) : base(message) { }
}
