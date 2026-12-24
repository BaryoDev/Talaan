using System.Globalization;

namespace EveryInvoice.Validation.Pdf;

/// <summary>
/// Reads just enough of a PDF to find its embedded files: cross-reference tables and streams,
/// object streams, and the standard encryption with an empty password. When the cross-reference
/// is damaged the file is scanned for objects instead.
/// </summary>
internal sealed class PdfFile
{
    private const int MaxObjects = 2_000_000;
    private const int MaxXrefSections = 4096;
    private const int MaxTreeNodes = 100_000;
    private const int MaxFilters = 16;
    private const int MaxLookups = 32;

    // Work allowed for any file, and for each of its bytes. Ordinary PDFs need less than one unit
    // per byte, because pages and images are never read. The most expensive honest ones are tagged
    // PDFs with a damaged cross-reference: every object must be looked at, and compressed objects
    // are ten times larger than in the file.
    private const long BaseWork = 256 * 1024 * 1024;
    private const int WorkPerByte = 16;

    // The same for objects that stay in memory. Few are needed to reach an embedded file.
    private const long BaseKept = 64 * 1024 * 1024;
    private const int KeptPerByte = 4;

    private readonly byte[] _data;
    private readonly PdfBudget _budget;
    private readonly PdfBudget _kept;
    private readonly PdfBudget _fileBudget;
    private readonly long _maxFileSize;
    private readonly PdfFilters _filters = new();
    private readonly Dictionary<int, Entry> _entries = new();
    private readonly Dictionary<int, object?> _cache = new();
    private readonly Dictionary<int, ObjectStream> _objectStreams = new();
    private readonly HashSet<int> _loading = new();
    private readonly PdfDict _trailer = new();
    private PdfDecryption? _decryption;
    private bool _scanned;
    private int _lookups;

    private readonly struct Entry
    {
        public Entry(int offset, int container, int generation) { Offset = offset; Container = container; Generation = generation; }
        public int Offset { get; }
        public int Container { get; }     // Number of the object stream, or 0.
        public int Generation { get; }
    }

    private sealed class ObjectStream
    {
        public byte[] Data = Array.Empty<byte>();
        public Dictionary<int, int> Offsets { get; } = new();
    }

    /// <summary>Opens a PDF whose embedded files may have at most <paramref name="maxFileSize"/> bytes each.</summary>
    public PdfFile(byte[] data, long maxFileSize)
    {
        _data = data;
        _maxFileSize = maxFileSize;
        _budget = new PdfBudget(BaseWork + (long)WorkPerByte * data.Length);
        _kept = new PdfBudget(BaseKept + (long)KeptPerByte * data.Length);
        _fileBudget = new PdfBudget(4 * maxFileSize); // For the embedded files, all together.
        if (Find(Ascii("%PDF-"), 0, Math.Min(data.Length, 4096)) < 0) throw new PdfFormatException("This is not a PDF file.");
        try
        {
            ReadCrossReferences();
        }
        catch (PdfFormatException e) when (e is not PdfLimitException)
        {
            Scan();
        }
        if (Resolve(_trailer["Root"]) is not PdfDict) Scan();
        SetUpDecryption();
    }

    private static byte[] Ascii(string s) => s.Select(c => (byte)c).ToArray();

    // Embedded files ---------------------------------------------------------------------------

    /// <summary>
    /// All embedded files with their names, in the order of the document. The content is unpacked
    /// only when asked for.
    /// </summary>
    public IEnumerable<(string Name, string Relationship, Func<byte[]> Content)> EmbeddedFiles()
    {
        var seen = new HashSet<int>();
        foreach (var spec in FileSpecs())
            if (Describe(spec, seen) is { } found)
                yield return found;
        if (seen.Count > 0) yield break;

        // Nothing where it belongs: look at every object before giving up.
        Scan();
        foreach (var (_, value) in EveryObject())
            if (value is PdfDict dict && dict["EF"] is not null && Describe(dict, seen) is { } found)
                yield return found;
    }

    private (string, string, Func<byte[]>)? Describe(PdfDict spec, HashSet<int> seen)
    {
        if (Resolve(spec["EF"]) is not PdfDict files) return null;
        foreach (var key in new[] { "UF", "F" })
        {
            if (Resolve(files[key]) is not PdfStream stream) continue;
            if (!seen.Add(stream.Start)) return null;
            var name = (Resolve(spec["UF"]) as PdfString ?? Resolve(spec["F"]) as PdfString)?.ToText() ?? "";
            return (name, (Resolve(spec["AFRelationship"]) as PdfName)?.Value ?? "", () => Decode(stream, _fileBudget, _maxFileSize));
        }
        return null;
    }

    private IEnumerable<PdfDict> FileSpecs()
    {
        if (Resolve(_trailer["Root"]) is not PdfDict catalog) yield break;
        if (Resolve(catalog["Names"]) is PdfDict names)
            foreach (var spec in NameTree(names["EmbeddedFiles"]))
                yield return spec;
        foreach (var item in Resolve(catalog["AF"]) as List<object?> ?? new List<object?>())
            if (Resolve(item) is PdfDict spec)
                yield return spec;
    }

    private IEnumerable<PdfDict> NameTree(object? root)
    {
        var pending = new Stack<object?>();
        var visited = new HashSet<int>();
        pending.Push(root);
        for (var count = 0; pending.Count > 0 && count < MaxTreeNodes; count++)
        {
            var item = pending.Pop();
            if (item is PdfRef r && !visited.Add(r.Number)) continue;
            if (Resolve(item) is not PdfDict node) continue;
            if (Resolve(node["Names"]) is List<object?> pairs)
                for (var i = 1; i < pairs.Count; i += 2)
                {
                    _budget.Charge(1);
                    if (Resolve(pairs[i]) is PdfDict spec)
                        yield return spec;
                }
            if (Resolve(node["Kids"]) is List<object?> kids)
                for (var i = kids.Count - 1; i >= 0; i--)
                {
                    _budget.Charge(1);
                    pending.Push(kids[i]);
                }
        }
    }

    // Objects ----------------------------------------------------------------------------------

    private object? Resolve(object? value)
    {
        for (var i = 0; i < 32 && value is PdfRef r; i++) value = Get(r.Number);
        return value is PdfRef ? null : value;
    }

    private object? Get(int number)
    {
        if (_cache.TryGetValue(number, out var known)) return known;
        if (!_entries.TryGetValue(number, out var entry) || !_loading.Add(number)) return null;
        try
        {
            // An object may need an object stream, whose length may be yet another object, and so on.
            if (++_lookups > MaxLookups) throw new PdfFormatException("PDF objects refer to each other too deeply.");
            object? value;
            var before = _budget.Used;
            if (entry.Container > 0)
            {
                var container = KeptObjectStream(entry.Container);
                before = _budget.Used; // The stream itself is counted once, there.
                value = container is null ? null : FromStream(container, number);
            }
            else
            {
                value = ReadIndirect(entry.Offset, out var actual);
                if (actual != number)
                {
                    // The table points to the wrong place. Rebuild it once from the file itself.
                    if (_scanned) return null;
                    Scan();
                    _loading.Remove(number);
                    return Get(number);
                }
                if (_decryption is not null) value = _decryption.DecryptStrings(value, number, entry.Generation);
            }
            _kept.Charge(_budget.Used - before);
            return _cache[number] = value;
        }
        finally
        {
            _lookups--;
            _loading.Remove(number);
        }
    }

    private object? ReadIndirect(int offset, out int number)
    {
        number = -1;
        if (offset < 0 || offset >= _data.Length) return null;
        var lexer = new PdfLexer(_data, _budget, offset);
        if (lexer.ReadObject() is not double n || lexer.ReadObject() is not double g
            || lexer.ReadObject() is not PdfKeyword { Value: "obj" }) return null;
        number = (int)n;
        var value = lexer.ReadObject();
        if (ReferenceEquals(value, PdfLexer.EndOfData) || value is PdfKeyword) return null;
        if (value is not PdfDict dict) return value;
        lexer.SkipSpace();
        var p = lexer.Position;
        if (!StartsWith("stream", p)) return dict;
        p += 6;
        if (p < _data.Length && _data[p] == '\r') p++;
        if (p < _data.Length && _data[p] == '\n') p++;
        return new PdfStream(dict, p, number, (int)g);
    }

    private ObjectStream? KeptObjectStream(int number)
    {
        if (_objectStreams.TryGetValue(number, out var known)) return known;
        // An object stream cannot be inside another one.
        if (!_entries.TryGetValue(number, out var place) || place.Container > 0) return null;
        if (Get(number) is not PdfStream stream) return null;
        var result = Open(stream);
        _kept.Charge(result.Data.Length + 32L * result.Offsets.Count);
        return _objectStreams[number] = result;
    }

    private ObjectStream Open(PdfStream stream)
    {
        var result = new ObjectStream { Data = Decode(stream, _budget, long.MaxValue) };
        if (Resolve(stream.Dict["N"]) is not double n || Resolve(stream.Dict["First"]) is not (double first and >= 0)) return result;
        var header = new PdfLexer(result.Data, _budget);
        for (var i = 0; i < Math.Min(n, MaxObjects); i++)
        {
            if (header.ReadObject() is not double id || header.ReadObject() is not double offset) break;
            if (!result.Offsets.ContainsKey(ToInt(id))) result.Offsets[ToInt(id)] = (int)Math.Min(first + offset, int.MaxValue);
        }
        return result;
    }

    private object? FromStream(ObjectStream stream, int number)
    {
        if (!stream.Offsets.TryGetValue(number, out var offset)) return null;
        var value = new PdfLexer(stream.Data, _budget, offset).ReadObject();
        return value is PdfKeyword || ReferenceEquals(value, PdfLexer.EndOfData) ? null : value;
    }

    // All objects one after the other, for a look at each. They are not kept: there may be a million.
    private IEnumerable<(int Number, object? Value)> EveryObject()
    {
        foreach (var group in _entries.GroupBy(e => e.Value.Container).OrderBy(g => g.Key).Select(g => (g.Key, Members: g.OrderBy(e => e.Key).ToList())).ToList())
        {
            ObjectStream? container = null;
            if (group.Key > 0 && (container = OrNull(() => _entries.TryGetValue(group.Key, out var e) && e.Container == 0
                && ReadIndirect(e.Offset, out _) is PdfStream stream ? Open(stream) : null)) is null) continue;
            foreach (var member in group.Members)
                yield return (member.Key, OrNull(() => container is not null ? FromStream(container, member.Key)
                    : ReadIndirect(member.Value.Offset, out _) is var value && _decryption is not null
                        ? _decryption.DecryptStrings(value, member.Key, member.Value.Generation) : value));
        }
    }

    // One damaged object should not hide the others.
    private T? OrNull<T>(Func<T?> read) where T : class
    {
        try
        {
            return read();
        }
        catch (PdfFormatException e) when (e is not PdfLimitException)
        {
            _budget.Charge(20_000); // An exception takes about as long as reading that much.
            return null;
        }
    }

    private byte[] Decode(PdfStream stream, PdfBudget budget, long limit)
    {
        var length = LengthOf(stream);
        _budget.Charge(length);
        var data = new byte[length];
        Buffer.BlockCopy(_data, stream.Start, data, 0, length);

        var filters = AsList(Resolve(stream.Dict["Filter"] ?? stream.Dict["F"]));
        var parameters = AsList(Resolve(stream.Dict["DecodeParms"] ?? stream.Dict["DP"]));
        if (_decryption is not null && (Resolve(stream.Dict["Type"]) as PdfName)?.Value != "XRef")
        {
            var identity = filters.Count > 0 && (Resolve(filters[0]) as PdfName)?.Value == "Crypt"
                && (parameters.Count == 0 || Resolve(parameters[0]) is not PdfDict { } p
                    || Resolve(p["Name"]) is not PdfName { Value: not "Identity" });
            if (!identity) data = _decryption.DecryptStream(data, stream.Number, stream.Generation,
                (Resolve(stream.Dict["Type"]) as PdfName)?.Value == "EmbeddedFile");
        }
        if (filters.Count > MaxFilters) throw new PdfFormatException("A PDF stream uses too many filters.");
        for (var i = 0; i < filters.Count; i++)
            if (Resolve(filters[i]) is PdfName name)
                data = _filters.Decode(data, name.Value, i < parameters.Count ? Resolve(parameters[i]) as PdfDict : null, Resolve, budget,
                    i == filters.Count - 1 || limit > long.MaxValue / 3 ? limit : limit * 3);
        if (data.Length > limit) throw new PdfLimitException("An embedded file in the PDF is larger than the size limit.");
        return data;
    }

    private static List<object?> AsList(object? value) => value switch
    {
        null => new List<object?>(),
        List<object?> list => list,
        _ => new List<object?> { value },
    };

    // The declared length is often wrong, so it only counts when endstream follows it.
    private int LengthOf(PdfStream stream)
    {
        if (Resolve(stream.Dict["Length"]) is double declared and >= 0 && stream.Start + declared <= _data.Length)
        {
            var p = stream.Start + (int)declared;
            for (var i = 0; i < 4 && p < _data.Length && PdfLexer.IsSpace(_data[p]); i++) p++;
            if (StartsWith("endstream", p)) return (int)declared;
        }
        var end = Find(Ascii("endstream"), stream.Start, _data.Length);
        if (end < 0) end = _data.Length;
        _budget.Charge(end - stream.Start);
        if (end > stream.Start && _data[end - 1] == '\n') end--;
        if (end > stream.Start && _data[end - 1] == '\r') end--;
        return end - stream.Start;
    }

    // Cross-references -------------------------------------------------------------------------

    private void ReadCrossReferences()
    {
        var marker = FindLast(Ascii("startxref"));
        if (marker < 0) throw new PdfFormatException("No startxref.");
        if (new PdfLexer(_data, _budget, marker + 9).ReadObject() is not double start) throw new PdfFormatException("No startxref value.");

        var pending = new Queue<double>();
        var visited = new HashSet<double>();
        pending.Enqueue(start);
        while (pending.Count > 0)
        {
            var offset = pending.Dequeue();
            if (!visited.Add(offset)) continue;
            if (visited.Count > MaxXrefSections) throw new PdfFormatException("Too many cross-reference sections.");
            if (offset < 0 || offset >= _data.Length) throw new PdfFormatException("A cross-reference points outside the file.");
            var lexer = new PdfLexer(_data, _budget, (int)offset);
            lexer.SkipSpace();
            var dict = StartsWith("xref", lexer.Position) ? ReadTable(lexer) : ReadXrefStream(lexer.Position);
            foreach (var pair in dict.Items)
                if (!_trailer.Items.ContainsKey(pair.Key)) _trailer.Items[pair.Key] = pair.Value;
            if (dict["XRefStm"] is double hybrid) pending.Enqueue(hybrid);
            if (dict["Prev"] is double previous) pending.Enqueue(previous);
        }
    }

    private PdfDict ReadTable(PdfLexer lexer)
    {
        lexer.Position += 4;
        while (true)
        {
            var item = lexer.ReadObject();
            if (item is PdfKeyword { Value: "trailer" })
                return lexer.ReadObject() as PdfDict ?? throw new PdfFormatException("The PDF trailer is damaged.");
            if (item is not double first || lexer.ReadObject() is not double count) throw new PdfFormatException("The cross-reference table is damaged.");
            for (var i = 0; i < count; i++)
            {
                if (lexer.ReadObject() is not double offset || lexer.ReadObject() is not double generation
                    || lexer.ReadObject() is not PdfKeyword kind) throw new PdfFormatException("The cross-reference table is damaged.");
                if (kind.Value == "n") AddEntry(first + i, new Entry(ToInt(offset), 0, ToInt(generation)));
            }
        }
    }

    private PdfDict ReadXrefStream(int offset)
    {
        if (ReadIndirect(offset, out _) is not PdfStream stream) throw new PdfFormatException("The cross-reference stream is damaged.");
        var widths = (stream.Dict["W"] as List<object?>)?.OfType<double>().Select(ToInt).ToArray();
        if (widths is not { Length: 3 } || widths.Any(w => w is < 0 or > 8) || widths.Sum() == 0)
            throw new PdfFormatException("The cross-reference stream is damaged.");
        var data = Decode(stream, _budget, long.MaxValue);
        var index = (stream.Dict["Index"] as List<object?>)?.OfType<double>().ToList()
            ?? new List<double> { 0, stream.Dict["Size"] is double size ? size : 0 };
        var p = 0;
        for (var i = 0; i + 1 < index.Count; i += 2)
            for (var k = 0; k < index[i + 1] && p + widths.Sum() <= data.Length; k++)
            {
                var type = widths[0] == 0 ? 1 : Field(widths[0]);
                var second = Field(widths[1]);
                var third = Field(widths[2]);
                if (type == 1) AddEntry(index[i] + k, new Entry(ToInt(second), 0, ToInt(third)));
                else if (type == 2) AddEntry(index[i] + k, new Entry(0, ToInt(second), 0));
            }
        return stream.Dict;

        double Field(int width)
        {
            double value = 0;
            for (var i = 0; i < width; i++) value = value * 256 + data[p++];
            return value;
        }
    }

    private static int ToInt(double value) => value is >= 0 and <= int.MaxValue ? (int)value : -1;

    // Newer sections are read first, so an entry that is already there wins.
    private void AddEntry(double number, Entry entry)
    {
        if (number is < 0 or > int.MaxValue) return;
        if (_entries.Count >= MaxObjects) throw new PdfFormatException("The PDF has too many objects.");
        if (!_entries.ContainsKey((int)number)) _entries[(int)number] = entry;
    }

    // Rebuilds the table by looking for "12 0 obj" everywhere. Later objects replace earlier ones.
    private void Scan()
    {
        if (_scanned) return;
        _scanned = true;
        _entries.Clear();
        _cache.Clear();
        _objectStreams.Clear();
        var word = Ascii("obj");
        var streams = new List<int>();
        for (var at = Find(word, 0, _data.Length); at >= 0; at = Find(word, at + 3, _data.Length))
        {
            var p = at;
            if (!BackOverSpace(ref p) || !BackOverDigits(ref p, out var generation) || !BackOverSpace(ref p)
                || !BackOverDigits(ref p, out var number)) continue;
            if (_entries.Count >= MaxObjects) throw new PdfFormatException("The PDF has too many objects.");
            _entries[number] = new Entry(p, 0, generation);
        }
        for (var at = Find(Ascii("trailer"), 0, _data.Length); at >= 0; at = Find(Ascii("trailer"), at + 7, _data.Length))
            if (new PdfLexer(_data, _budget, at + 7).ReadObject() is PdfDict dict)
                foreach (var pair in dict.Items) _trailer.Items[pair.Key] = pair.Value;

        foreach (var pair in _entries.OrderBy(e => e.Value.Offset).ToList())
        {
            var value = OrNull(() => ReadIndirect(pair.Value.Offset, out _));
            var type = ((value as PdfStream)?.Dict ?? value as PdfDict)?["Type"] as PdfName;
            if (type?.Value == "ObjStm" && value is PdfStream) streams.Add(pair.Key);
            else if (type?.Value == "Catalog" && !_trailer.Items.ContainsKey("Root")) _trailer.Items["Root"] = new PdfRef(pair.Key, 0);
            else if (type?.Value == "XRef" && value is PdfStream table)
                foreach (var item in table.Dict.Items) _trailer.Items[item.Key] = item.Value;
        }
        SetUpDecryption();
        foreach (var number in streams)
        {
            var stream = OrNull(() => ReadIndirect(_entries[number].Offset, out _) is PdfStream s ? Open(s) : null);
            if (stream is null) continue;
            foreach (var inner in stream.Offsets.Keys)
            {
                if (_entries.Count >= MaxObjects) throw new PdfFormatException("The PDF has too many objects.");
                if (!_entries.ContainsKey(inner)) _entries[inner] = new Entry(0, number, 0);
            }
        }
        if (Resolve(_trailer["Root"]) is PdfDict) return;
        foreach (var (number, value) in EveryObject())
            if (value is PdfDict d && d["Type"] is PdfName { Value: "Catalog" })
            {
                _trailer.Items["Root"] = new PdfRef(number, 0);
                return;
            }
    }

    private bool BackOverSpace(ref int p)
    {
        var start = p;
        while (p > 0 && PdfLexer.IsSpace(_data[p - 1])) p--;
        return p < start;
    }

    private bool BackOverDigits(ref int p, out int value)
    {
        var end = p;
        while (p > 0 && end - p < 10 && _data[p - 1] is >= (byte)'0' and <= (byte)'9') p--;
        return int.TryParse(PdfLexer.Latin1(_data, p, end - p), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private void SetUpDecryption()
    {
        if (_decryption is not null || _trailer["Encrypt"] is not { } encrypt) return;
        // The encryption dictionary itself is never encrypted.
        var dict = encrypt is PdfRef r && _entries.TryGetValue(r.Number, out var entry) && entry.Container == 0
            ? ReadIndirect(entry.Offset, out _) as PdfDict : encrypt as PdfDict;
        if (dict is null) return;
        var id = (Resolve(_trailer["ID"]) as List<object?>)?.FirstOrDefault() as PdfString;
        _decryption = PdfDecryption.Create(dict, id?.Bytes ?? Array.Empty<byte>(), Resolve);
        _cache.Clear();
        _objectStreams.Clear();
    }

    // Byte search ------------------------------------------------------------------------------

    private bool StartsWith(string text, int at)
    {
        if (at < 0 || at + text.Length > _data.Length) return false;
        for (var i = 0; i < text.Length; i++)
            if (_data[at + i] != text[i]) return false;
        return true;
    }

    private int Find(byte[] what, int from, int to)
    {
        while (from + what.Length <= to)
        {
            var at = Array.IndexOf(_data, what[0], from, to - from - what.Length + 1);
            if (at < 0) return -1;
            var i = 1;
            while (i < what.Length && _data[at + i] == what[i]) i++;
            if (i == what.Length) return at;
            from = at + 1;
        }
        return -1;
    }

    private int FindLast(byte[] what)
    {
        for (var at = _data.Length - what.Length; at >= 0; at--)
        {
            var i = 0;
            while (i < what.Length && _data[at + i] == what[i]) i++;
            if (i == what.Length) return at;
        }
        return -1;
    }
}
