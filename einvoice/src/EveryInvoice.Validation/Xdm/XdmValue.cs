namespace EveryInvoice.Validation.Xdm;

/// <summary>A value of the XPath data model: a sequence of items. A single item is its own sequence of length
/// one, which keeps the common case free of allocations.</summary>
internal abstract class XdmValue
{
    public static readonly XdmValue Empty = new ItemList(Array.Empty<Item>(), 0);

    public abstract int Count { get; }
    public abstract Item this[int index] { get; }
}

/// <summary>A node or an atomic value.</summary>
internal abstract class Item : XdmValue
{
    public sealed override int Count => 1;
    public sealed override Item this[int index] => this;

    /// <summary>The string value (fn:string).</summary>
    public abstract string StringValue { get; }
}

internal sealed class ItemList : XdmValue
{
    private readonly Item[] _items;
    private readonly int _count;

    public ItemList(Item[] items, int count)
    {
        _items = items;
        _count = count;
    }

    public override int Count => _count;
    public override Item this[int index] => _items[index];
}

/// <summary>Collects items and hands them over without copying.</summary>
internal struct SequenceBuilder
{
    private Item? _first;
    private Item[]? _items;
    private int _count;

    public readonly int Count => _count;
    public readonly Item this[int index] => _items is null ? _first! : _items[index];

    public void Add(Item item)
    {
        if (_count == 0) { _first = item; _count = 1; return; }
        if (_items is null)
        {
            _items = new Item[4];
            _items[0] = _first!;
        }
        else if (_count == _items.Length)
        {
            Array.Resize(ref _items, _count * 2);
        }
        _items[_count++] = item;
    }

    public void AddRange(XdmValue value)
    {
        if (value is Item item) { Add(item); return; }
        for (int i = 0, n = value.Count; i < n; i++) Add(value[i]);
    }

    public readonly XdmValue ToValue() =>
        _count == 0 ? XdmValue.Empty : _count == 1 ? _first! : new ItemList(_items!, _count);

    /// <summary>For node sequences: sorts into document order and removes duplicates.</summary>
    public readonly XdmValue ToDocumentOrder()
    {
        if (_count < 2) return ToValue();
        Array.Sort(_items!, 0, _count, NodeOrder.Instance);
        int w = 1;
        for (int r = 1; r < _count; r++)
            if (XdmNode.CompareOrder((XdmNode)_items![r], (XdmNode)_items[w - 1]) != 0) _items[w++] = _items[r];
        return w == 1 ? _items![0] : new ItemList(_items!, w);
    }

    private sealed class NodeOrder : IComparer<Item>
    {
        public static readonly NodeOrder Instance = new();
        public int Compare(Item? x, Item? y) => XdmNode.CompareOrder((XdmNode)x!, (XdmNode)y!);
    }
}
