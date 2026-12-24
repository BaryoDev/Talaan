namespace EveryInvoice.Validation.Xdm;

/// <summary>An expanded name (namespace URI + local name) with a precomputed hash, so that unequal names are
/// told apart by one integer comparison.</summary>
internal sealed class XName : IEquatable<XName>
{
    public readonly string Namespace;
    public readonly string Local;
    public readonly int Hash;

    public XName(string ns, string local)
    {
        Namespace = ns;
        Local = local;
        // The framework's own string hash is seeded per process, so a stranger's document cannot be built to collide.
        Hash = unchecked(local.GetHashCode() * 31 + ns.GetHashCode());
    }

    public bool Matches(XName other) =>
        ReferenceEquals(this, other) ||
        (Hash == other.Hash && Local == other.Local && Namespace == other.Namespace);

    public bool Equals(XName? other) => other is not null && Matches(other);
    public override bool Equals(object? obj) => obj is XName n && Matches(n);
    public override int GetHashCode() => Hash;
    public override string ToString() => Namespace.Length == 0 ? Local : "Q{" + Namespace + "}" + Local;
}
