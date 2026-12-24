using System.Text;

namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Builds the path of the current element while reading, in the form the official checker uses:
/// /Q{namespace}Invoice[1]/Q{namespace}ID[2].
/// </summary>
internal sealed class LocationPath
{
    private readonly List<(string Name, string Namespace, int Index, Dictionary<(string, string), int>? Children)> _steps =
        new() { ("", "", 0, null) };

    public void Push(string name, string ns)
    {
        var parent = _steps[_steps.Count - 1];
        var counts = parent.Children ?? new Dictionary<(string, string), int>();
        counts.TryGetValue((name, ns), out var index);
        counts[(name, ns)] = ++index;
        parent.Children = counts;
        _steps[_steps.Count - 1] = parent;
        _steps.Add((name, ns, index, null));
    }

    public void Pop() => _steps.RemoveAt(_steps.Count - 1);

    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var step in _steps.Skip(1))
            sb.Append("/Q{").Append(step.Namespace).Append('}').Append(step.Name).Append('[').Append(step.Index).Append(']');
        return sb.ToString();
    }
}
