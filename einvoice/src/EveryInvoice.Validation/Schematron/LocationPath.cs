using System.Globalization;
using System.Text;
using EveryInvoice.Validation.Xdm;

namespace EveryInvoice.Validation.Schematron;

/// <summary>Writes the path of a node the way SchXslt, the compiler behind the KoSIT files, does:
/// /Q{namespace}Invoice[1]/Q{namespace}ID[1].</summary>
internal static class LocationPath
{
    public static string Of(XdmNode node)
    {
        var path = new List<XdmNode>();
        for (XdmNode? n = node; n is not null; n = n.Parent)
            if (n.Kind != NodeKind.Document) path.Add(n);
        if (path.Count == 0) return "/";
        var sb = new StringBuilder(path.Count * 90);
        for (int i = path.Count - 1; i >= 0; i--) Append(sb.Append('/'), path[i]);
        return sb.ToString();
    }

    private static void Append(StringBuilder sb, XdmNode n)
    {
        switch (n.Kind)
        {
            case NodeKind.Element:
                sb.Append("Q{").Append(n.Name.Namespace).Append('}').Append(n.Name.Local);
                break;
            case NodeKind.Attribute:
                sb.Append("@Q{").Append(n.Name.Namespace).Append('}').Append(n.Name.Local);
                return;
            case NodeKind.ProcessingInstruction:
                sb.Append("processing-instruction(\"").Append(n.Name.Local).Append("\")");
                break;
            case NodeKind.Comment:
                sb.Append("comment()");
                break;
            default:
                sb.Append("text()");
                break;
        }
        int position = 1;
        if (n.Kind == NodeKind.Element && n.Parent is { IsWide: true } parent)
            position += XdmDocument.LowerBound(parent.ChildrenNamed(n.Name), n.Order);
        else for (XdmNode? s = n.PreviousSibling; s is not null; s = s.PreviousSibling)
            if (s.Kind == n.Kind && s.Name.Matches(n.Name)) position++;
        sb.Append('[').Append(position.ToString(CultureInfo.InvariantCulture)).Append(']');
    }
}
