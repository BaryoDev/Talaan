namespace EveryInvoice.Ksef;

/// <summary>The Polish tax number: ten digits, the last one is a check digit.</summary>
public static class Nip
{
    private static readonly int[] Weights = { 6, 5, 7, 2, 3, 4, 5, 6, 7 };

    /// <summary>True for ten digits with a right check digit. Spaces, dashes and PL are not accepted.</summary>
    public static bool IsValid(string? nip)
    {
        if (nip is not { Length: 10 }) return false;
        var sum = 0;
        for (var i = 0; i < 10; i++)
        {
            if (nip[i] is < '0' or > '9') return false;
            if (i < 9) sum += (nip[i] - '0') * Weights[i];
        }
        return sum % 11 == nip[9] - '0';
    }

    /// <summary>Takes away spaces, dashes and a leading PL. Returns null when no ten digits are left.</summary>
    public static string? Normalize(string? number)
    {
        if (number is null) return null;
        var text = new string(number.Where(c => c is not (' ' or '-' or '\u00a0')).ToArray()).ToUpperInvariant();
        if (text.StartsWith("PL", StringComparison.Ordinal)) text = text.Substring(2);
        return text.Length == 10 && text.All(c => c is >= '0' and <= '9') ? text : null;
    }
}
