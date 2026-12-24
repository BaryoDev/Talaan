using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.XPath;

internal enum Axis : byte
{
    Child, Descendant, Attribute, Self, DescendantOrSelf, FollowingSibling, Following, Namespace,
    Parent, Ancestor, PrecedingSibling, Preceding, AncestorOrSelf,
}

/// <summary>One predicate, with what the parser found out about it.</summary>
internal sealed class Predicate
{
    public readonly Expr Condition;
    /// <summary>True when the value cannot be a number and neither position() nor last() occurs: a plain filter.</summary>
    public readonly bool IsPlain;
    /// <summary>For [3] the number 3, otherwise 0.</summary>
    public readonly int Index;
    /// <summary>Set inside match patterns, where an error means "does not match".</summary>
    public bool ErrorIsFalse;

    public Predicate(Expr condition, bool usesPosition)
    {
        Condition = condition;
        IsPlain = !usesPosition && condition.Kind is ValueKind.Boolean or ValueKind.Nodes or ValueKind.OtherAtomic;
        if (condition is Literal { Value: IntegerItem i })
        {
            IsPlain = false;
            Index = i.Value.Sign > 0 && i.Value <= int.MaxValue ? (int)i.Value : int.MaxValue;
        }
    }

    /// <summary>Tests the item the context is set to.</summary>
    public bool Holds(Context c)
    {
        c.Env.Spend(1);
        if (!ErrorIsFalse) return Evaluate(c);
        var state = new Context.State(c);
        c.Current = c.Item;
        try
        {
            return Evaluate(c);
        }
        catch (XPathException e) when (!e.IsLimit)
        {
            c.Restore(state);
            c.Env.SpendOnError();
            return false;
        }
        finally
        {
            c.Current = state.Current;
        }
    }

    private bool Evaluate(Context c)
    {
        if (IsPlain) return Condition.Test(c);
        if (Index != 0) return c.Position == Index;
        XdmValue v = Condition.Eval(c);
        if (v is NumericItem n)
            return n is IntegerItem i ? i.Value == c.Position : n.ToDouble() == c.Position;
        return Expr.EffectiveBoolean(v);
    }

    /// <summary>Keeps the items for which the predicate holds; the order given is the order positions count in.</summary>
    public XdmValue Filter(XdmValue items, Context c)
    {
        int n = items.Count;
        if (n == 0) return items;
        if (Index != 0) return Index <= n ? items[Index - 1] : XdmValue.Empty;
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Size = n;
        XdmValue result;
        if (n == 1)
        {
            c.Item = items[0];
            c.Position = 1;
            result = Holds(c) ? items : XdmValue.Empty;
        }
        else
        {
            var kept = new SequenceBuilder();
            for (int i = 0; i < n; i++)
            {
                Item item = items[i];
                c.Item = item;
                c.Position = i + 1;
                if (Holds(c)) kept.Add(item);
            }
            result = kept.Count == n ? items : kept.ToValue();
        }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
        return result;
    }
}

/// <summary>primary[predicate]</summary>
internal sealed class FilterExpr : Expr
{
    public readonly Expr Base;
    public readonly Predicate Predicate;

    public FilterExpr(Expr @base, Predicate predicate)
    {
        Base = @base;
        Predicate = predicate;
    }

    public override ValueKind Kind => Base.Kind;
    public override StaticNumber Number => Base.Number;
    public override bool AtMostOne => Predicate.Index != 0 || Base.AtMostOne;
    public override XdmValue Eval(Context c) => Predicate.Filter(Base.Eval(c), c);
    public override bool Test(Context c) => Kind == ValueKind.Nodes ? Exists(c) : base.Test(c);

    public override bool Exists(Context c)
    {
        XdmValue items = Base.Eval(c);
        int n = items.Count;
        if (n == 0) return false;
        if (Predicate.Index != 0) return Predicate.Index <= n;
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Size = n;
        bool found = false;
        for (int i = 0; i < n && !found; i++)
        {
            c.Item = items[i];
            c.Position = i + 1;
            found = Predicate.Holds(c);
        }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
        return found;
    }
}

/// <summary>axis::test[predicates]</summary>
internal sealed class StepExpr : Expr
{
    public readonly Axis Axis;
    public readonly NodeTest NodeTest;
    public readonly Predicate[] Predicates;
    private readonly bool _plain;

    public StepExpr(Axis axis, NodeTest nodeTest, Predicate[] predicates)
    {
        Axis = axis;
        NodeTest = nodeTest;
        Predicates = predicates;
        _plain = true;
        foreach (Predicate p in predicates) _plain &= p.IsPlain;
    }

    public bool HasOnlyPlainPredicates => _plain;

    public override bool AtMostOne => Axis is Axis.Self or Axis.Parent || (Axis == Axis.Attribute && NodeTest.Name is not null)
        || Array.Exists(Predicates, p => p.Index != 0);

    public override ValueKind Kind => ValueKind.Nodes;

    private static XdmNode ContextNode(Context c) =>
        c.Item as XdmNode ?? throw (c.Item is null ? ContextItemExpr.NoFocus() : new XPathException("XPTY0020", "The context item of a step is not a node."));

    public override XdmValue Eval(Context c)
    {
        XdmNode n = ContextNode(c);
        if (Axis == Axis.Child && Predicates.Length == 1 && Predicates[0].Index is > 0 and var index) return ChildAt(n, index, c);
        var found = new SequenceBuilder();
        Collect(n, ref found, c);
        if (found.Count == 0) return XdmValue.Empty;
        XdmValue result = found.ToValue();
        foreach (Predicate p in Predicates)
        {
            result = p.Filter(result, c);
            if (result.Count == 0) return result;
        }
        return Axis >= Axis.Parent && result.Count > 1 ? Reverse(result) : result;
    }

    // The children to look at when an index knows them, otherwise null.
    private XdmNode[]? Indexed(XdmNode n) =>
        n.IsWide && NodeTest.Name is not null && NodeTest.Kind == NodeTestKind.Element ? n.ChildrenNamed(NodeTest.Name) : null;

    public override void Collect(Context c, List<Item> into)
    {
        if (!_plain || Predicates.Length == 0 || Axis >= Axis.Parent) { base.Collect(c, into); return; }
        var found = new SequenceBuilder();
        Collect(ContextNode(c), ref found, c);
        XdmValue nodes = found.ToValue();
        for (int i = 0; i < nodes.Count; i++)
            if (Passes((XdmNode)nodes[i], c)) into.Add(nodes[i]);
    }

    private XdmValue ChildAt(XdmNode n, int index, Context c)
    {
        if (Indexed(n) is { } named)
        {
            c.Env.Spend(1);
            return index <= named.Length ? named[index - 1] : XdmValue.Empty;
        }
        for (XdmNode? k = n.FirstChild; k is not null; k = k.NextSibling)
        {
            c.Env.Spend(1);
            if (NodeTest.Matches(k) && --index == 0) return k;
        }
        return XdmValue.Empty;
    }

    private static XdmValue Reverse(XdmValue v)
    {
        int n = v.Count;
        var items = new Item[n];
        for (int i = 0; i < n; i++) items[n - 1 - i] = v[i];
        return new ItemList(items, n);
    }

    public override bool Test(Context c) => Exists(c);

    public override bool Exists(Context c)
    {
        if (!_plain) return Eval(c).Count != 0;
        XdmNode n = ContextNode(c);
        switch (Axis)
        {
            case Axis.Child:
                if (Indexed(n) is { } named)
                {
                    c.Env.Spend(1);
                    foreach (XdmNode k in named)
                    {
                        c.Env.Spend(1);
                        if (Passes(k, c)) return true;
                    }
                    return false;
                }
                for (XdmNode? k = n.FirstChild; k is not null; k = k.NextSibling)
                {
                    c.Env.Spend(1);
                    if (NodeTest.Matches(k) && Passes(k, c)) return true;
                }
                return false;
            case Axis.Attribute:
                foreach (XdmNode a in n.Attributes)
                    if (NodeTest.Matches(a) && Passes(a, c)) return true;
                return false;
            case Axis.Descendant when n.Document.Elements.Length != 0 && NodeTest.Kind == NodeTestKind.Element:
            {
                XdmNode[] nodes = NodeTest.Name is not null ? n.Document.ElementsNamed(NodeTest.Name) : n.Document.Elements;
                XdmDocument.SubtreeRange(nodes, n, out int start, out int end);
                for (int i = start; i < end; i++)
                {
                    c.Env.Spend(1);
                    if (NodeTest.Matches(nodes[i]) && Passes(nodes[i], c)) return true;
                }
                return false;
            }
            default:
                return Eval(c).Count != 0;
        }
    }

    private bool Passes(XdmNode n, Context c)
    {
        if (Predicates.Length == 0) return true;
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Item = n;
        c.Position = 1;
        c.Size = 1;
        bool ok = true;
        foreach (Predicate p in Predicates)
            if (!p.Holds(c)) { ok = false; break; }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
        return ok;
    }

    public override string? EvalString(Context c)
    {
        // The usual argument is one child or attribute; look for it without building a sequence.
        if (Predicates.Length == 0 && Axis is Axis.Child or Axis.Attribute)
        {
            XdmNode n = ContextNode(c);
            XdmNode? found = null;
            if (Axis == Axis.Child && Indexed(n) is { } named)
            {
                c.Env.Spend(1);
                if (named.Length > 1) throw TooMany();
                if (named.Length == 1) found = named[0];
            }
            else if (Axis == Axis.Child)
            {
                for (XdmNode? k = n.FirstChild; k is not null; k = k.NextSibling)
                {
                    c.Env.Spend(1);
                    if (!NodeTest.Matches(k)) continue;
                    if (found is not null) throw TooMany();
                    found = k;
                }
            }
            else
            {
                foreach (XdmNode a in n.Attributes)
                {
                    if (!NodeTest.Matches(a)) continue;
                    if (found is not null) throw TooMany();
                    found = a;
                }
            }
            return found?.StringValue;
        }
        return base.EvalString(c);
    }

    // Adds the nodes of the axis that pass the node test, in axis order.
    private void Collect(XdmNode n, ref SequenceBuilder found, Context c)
    {
        Env env = c.Env;
        switch (Axis)
        {
            case Axis.Child:
                if (Indexed(n) is { } named)
                {
                    env.Spend(named.Length + 1);
                    foreach (XdmNode k in named) found.Add(k);
                    break;
                }
                for (XdmNode? k = n.FirstChild; k is not null; k = k.NextSibling)
                {
                    env.Spend(1);
                    if (NodeTest.Matches(k)) found.Add(k);
                }
                break;
            case Axis.Attribute:
                foreach (XdmNode a in n.Attributes)
                    if (NodeTest.Matches(a)) found.Add(a);
                break;
            case Axis.Self:
                if (NodeTest.Matches(n)) found.Add(n);
                break;
            case Axis.DescendantOrSelf:
                if (NodeTest.Matches(n)) found.Add(n);
                goto case Axis.Descendant;
            case Axis.Descendant:
                if (NodeTest.Kind == NodeTestKind.Element && n.Document.Elements.Length != 0)
                {
                    XdmNode[] nodes = NodeTest.Name is not null ? n.Document.ElementsNamed(NodeTest.Name) : n.Document.Elements;
                    XdmDocument.SubtreeRange(nodes, n, out int start, out int end);
                    env.Spend(end - start);
                    bool all = NodeTest.Name is not null || NodeTest.IsAnyElement;
                    for (int i = start; i < end; i++)
                        if (all || NodeTest.Matches(nodes[i])) found.Add(nodes[i]);
                    break;
                }
                for (XdmNode? d = n.FirstChild; d is not null; d = d.NextInSubtree(n))
                {
                    env.Spend(1);
                    if (NodeTest.Matches(d)) found.Add(d);
                }
                break;
            case Axis.Parent:
                if (n.Parent is not null && NodeTest.Matches(n.Parent)) found.Add(n.Parent);
                break;
            case Axis.AncestorOrSelf:
            case Axis.Ancestor:
                for (XdmNode? a = Axis == Axis.Ancestor ? n.Parent : n; a is not null; a = a.Parent)
                {
                    env.Spend(1);
                    if (NodeTest.Matches(a)) found.Add(a);
                }
                break;
            case Axis.FollowingSibling:
                for (XdmNode? s = n.NextSibling; s is not null; s = s.NextSibling)
                {
                    env.Spend(1);
                    if (NodeTest.Matches(s)) found.Add(s);
                }
                break;
            case Axis.PrecedingSibling:
                for (XdmNode? s = n.PreviousSibling; s is not null; s = s.PreviousSibling)
                {
                    env.Spend(1);
                    if (NodeTest.Matches(s)) found.Add(s);
                }
                break;
            case Axis.Following:
            {
                XdmNode start = n.Kind is NodeKind.Attribute or NodeKind.Namespace ? n.Parent! : n;
                XdmNode root = n.Root;
                XdmNode? f = n.Kind is NodeKind.Attribute or NodeKind.Namespace ? start.NextInSubtree(root) : AfterSubtree(start, root);
                for (; f is not null; f = f.NextInSubtree(root))
                {
                    env.Spend(1);
                    if (NodeTest.Matches(f)) found.Add(f);
                }
                break;
            }
            case Axis.Preceding:
            {
                XdmNode start = n.Kind is NodeKind.Attribute or NodeKind.Namespace ? n.Parent! : n;
                var before = new List<XdmNode>();
                XdmNode root = n.Root;
                for (XdmNode? p = root.FirstChild; p is not null && p.Order < start.Order; p = p.NextInSubtree(root))
                {
                    env.Spend(1);
                    if (p.LastDescendantOrder < start.Order && NodeTest.Matches(p)) before.Add(p);
                }
                for (int i = before.Count - 1; i >= 0; i--) found.Add(before[i]);
                break;
            }
            case Axis.Namespace:
                if (n.Kind != NodeKind.Element) break;
                foreach (KeyValuePair<string, string> ns in n.InScopeNamespaces())
                {
                    var node = new XdmNode(n.Document, NodeKind.Namespace, new XName("", ns.Key), "", ns.Value) { Parent = n, Order = n.Order, LastDescendantOrder = n.Order };
                    if (NodeTest.Matches(node)) found.Add(node);
                }
                break;
        }
    }

    private static XdmNode? AfterSubtree(XdmNode n, XdmNode root)
    {
        for (XdmNode? a = n; a is not null && !ReferenceEquals(a, root); a = a.Parent)
            if (a.NextSibling is not null) return a.NextSibling;
        return null;
    }
}

/// <summary>left/right: evaluates the right side with each node of the left as the focus.</summary>
internal sealed class PathExpr : Expr
{
    public readonly Expr Left, Right;

    public PathExpr(Expr left, Expr right)
    {
        Left = left;
        Right = right;
    }

    public override ValueKind Kind => Right.Kind;
    public override StaticNumber Number => Right.Number;

    public override XdmValue Eval(Context c)
    {
        XdmValue left = Left.Eval(c);
        int n = left.Count;
        if (n == 0) return left;
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Size = n;
        XdmValue result;
        if (n == 1)
        {
            c.Item = Node(left[0]);
            c.Position = 1;
            result = Right.Eval(c);
            if (Right is not (StepExpr or PathExpr) && result.Count > 1) result = Finish(result);
        }
        else
        {
            var all = new SequenceBuilder();
            // Results mostly arrive in document order already; sorting is only needed when they do not.
            bool nodes = false, atoms = false, ordered = true;
            XdmNode? last = null;
            for (int i = 0; i < n; i++)
            {
                c.Env.Spend(1);
                c.Item = Node(left[i]);
                c.Position = i + 1;
                XdmValue part = Right.Eval(c);
                for (int j = 0, m = part.Count; j < m; j++)
                {
                    Item item = part[j];
                    if (item is XdmNode node)
                    {
                        nodes = true;
                        if (ordered && last is not null && XdmNode.CompareOrder(last, node) >= 0) ordered = false;
                        last = node;
                    }
                    else
                    {
                        atoms = true;
                    }
                    all.Add(item);
                }
            }
            if (nodes && atoms) throw Mixed();
            result = ordered ? all.ToValue() : all.ToDocumentOrder();
        }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
        return result;
    }

    public override bool AtMostOne => Left.AtMostOne && Right.AtMostOne;

    public override void Collect(Context c, List<Item> into)
    {
        // Nodes are not sorted here; callers ask only whether some item will do.
        XdmValue left = Left.Eval(c);
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Size = left.Count;
        for (int i = 0; i < left.Count; i++)
        {
            c.Env.Spend(1);
            c.Item = Node(left[i]);
            c.Position = i + 1;
            Right.Collect(c, into);
        }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
    }

    private static XdmValue Finish(XdmValue v)
    {
        var all = new SequenceBuilder();
        int nodes = 0, n = v.Count;
        for (int i = 0; i < n; i++)
        {
            if (v[i] is XdmNode) nodes++;
            all.Add(v[i]);
        }
        if (nodes == 0) return v;
        return nodes == n ? all.ToDocumentOrder() : throw Mixed();
    }

    private static XPathException Mixed() => new("XPTY0018", "A path returns both nodes and values.");

    private static Item Node(Item item) =>
        item is XdmNode ? item : throw new XPathException("XPTY0019", "The left side of \"/\" is not a node.");

    public override bool Test(Context c) => Right.Kind == ValueKind.Nodes ? Exists(c) : base.Test(c);

    public override bool Exists(Context c)
    {
        XdmValue left;
        XPathException? error = null;
        var state = new Context.State(c);
        try
        {
            left = Left.Eval(c);
        }
        catch (XPathException e) when (!e.IsLimit)
        {
            // As in Saxon a node found before the error is enough.
            c.Restore(state);
            c.Env.SpendOnError();
            var before = new SequenceBuilder();
            foreach (Item i in UpToError(Left, c, out error)) before.Add(i);
            left = before.ToValue();
        }
        int n = left.Count;
        if (n == 0) return error is null ? false : throw error;
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Size = n;
        bool found = false;
        for (int i = 0; i < n && !found; i++)
        {
            c.Env.Spend(1);
            c.Item = Node(left[i]);
            c.Position = i + 1;
            found = Right.Exists(c);
        }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
        return found || error is null ? found : throw error;
    }
}

/// <summary>A path from the document node that reads no local variable and no current(): its value is the same
/// wherever it stands, so it is remembered from its second use on. Rules that repeat such a path for every line would
/// otherwise take quadratic time.</summary>
internal sealed class AbsolutePathExpr : Expr
{
    internal sealed class Memory
    {
        public XdmValue? Value;
        public bool? Exists;
    }

    private readonly Expr _path;

    public AbsolutePathExpr(Expr path) => _path = path;

    public override ValueKind Kind => _path.Kind;
    public override StaticNumber Number => _path.Number;
    public override bool AtMostOne => _path.AtMostOne;
    public override void Collect(Context c, List<Item> into) => _path.Collect(c, into);

    public override XdmValue Eval(Context c)
    {
        Memory? m = c.Env.Remember(this, c.Item);
        if (m is null) return _path.Eval(c);
        return m.Value ??= _path.Eval(c);
    }

    public override bool Test(Context c) => Kind == ValueKind.Nodes ? Exists(c) : base.Test(c);

    public override bool Exists(Context c)
    {
        Memory? m = c.Env.Remember(this, c.Item);
        if (m is null) return _path.Exists(c);
        return m.Exists ??= m.Value is null ? _path.Exists(c) : m.Value.Count != 0;
    }
}

/// <summary>left ! right: like a path, without sorting and for any items.</summary>
internal sealed class SimpleMapExpr : Expr
{
    private readonly Expr _left, _right;

    public SimpleMapExpr(Expr left, Expr right)
    {
        _left = left;
        _right = right;
    }

    public override StaticNumber Number => _right.Number;

    public override XdmValue Eval(Context c)
    {
        XdmValue left = _left.Eval(c);
        int n = left.Count;
        if (n == 0) return left;
        Item? outer = c.Item;
        int position = c.Position, size = c.Size;
        c.Size = n;
        var all = new SequenceBuilder();
        for (int i = 0; i < n; i++)
        {
            c.Env.Spend(1);
            c.Item = left[i];
            c.Position = i + 1;
            all.AddRange(_right.Eval(c));
        }
        c.Item = outer;
        c.Position = position;
        c.Size = size;
        return all.ToValue();
    }
}
