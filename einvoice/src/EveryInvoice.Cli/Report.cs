using EveryInvoice.Rules;
using EveryInvoice.Validation;

namespace EveryInvoice.Cli;

/// <summary>The report for people. Format errors and rule errors are kept apart on purpose.</summary>
internal static class Report
{
    private const int MaxPerRule = 3;

    public static bool Print(string file, (CheckResult? Result, string? Error, string? Note) check, bool german)
    {
        string T(string en, string de) => german ? de : en;
        Console.WriteLine(file);
        if (check.Result is not { } result)
        {
            Console.WriteLine("  " + T("NOT CHECKED: ", "NICHT GEPRÜFT: ") + check.Error);
            Console.WriteLine();
            return false;
        }

        var formatErrors = result.FormatErrors.Where(f => !f.IsAdvisory).ToList();
        var blocking = result.RuleFindings.Where(f => f.IsBlocking).ToList();
        Console.WriteLine("  " + (result.IsValid ? T("PASSED the rules listed below", "BESTANDEN nach den unten genannten Regeln")
            : result.Scenario is null ? T("NO VERDICT", "KEIN ERGEBNIS")
            : !result.SchemaValid ? T("FAILED the format check", "FORMATPRÜFUNG NICHT BESTANDEN")
            : T("FAILED the rules listed below", "NICHT BESTANDEN nach den unten genannten Regeln")));
        if (result.Scenario is not null) Console.WriteLine("  " + T("Kind of document: ", "Art des Dokuments: ") + result.Scenario);
        if (result.ProfileId is "urn:factur-x.eu:1p0:minimum" or "urn:factur-x.eu:1p0:basicwl")
            Console.WriteLine("  " + T("Note: this profile has no invoice lines, so the XML alone is not a complete invoice under EN 16931.",
                "Hinweis: Dieses Profil hat keine Rechnungspositionen, das XML allein ist also keine vollständige Rechnung nach EN 16931."));
        if (check.Note is not null) Console.WriteLine("  " + T("Note: ", "Hinweis: ") + check.Note);
        if (result.Error is not null) Console.WriteLine("  " + result.Error);
        if (result.Scenario is null && RuleSetFor(result.ProfileId) is { } better)
            Console.WriteLine("  " + T($"Rules for this profile: --ruleset {better} (see everyinvoice rules list)", $"Regeln für dieses Profil: --ruleset {better} (siehe everyinvoice rules list)"));

        Section(T("Format errors (the file does not follow its XML format)", "Formatfehler (die Datei folgt nicht ihrem XML-Format)"), formatErrors);
        if (!result.SchemaValid && result.Scenario is not null && !result.RuleFindings.Any())
            Console.WriteLine("  " + T("The business rules were not run because of the format errors.", "Die Geschäftsregeln wurden wegen der Formatfehler nicht geprüft."));
        Section(T("Rule errors", "Regelfehler"), blocking);
        Section(T("Warnings", "Warnungen"), result.RuleFindings.Where(f => !f.IsAdvisory && f.Severity == Severity.Warning).ToList());
        Section(T("For information", "Zur Information"), result.RuleFindings.Where(f => !f.IsAdvisory && f.Severity == Severity.Information).ToList());
        Section(T("Not part of a verdict", "Nicht Teil eines Ergebnisses"), result.Findings.Where(f => f.IsAdvisory).ToList());

        if (result.RulesChecked.Count > 0)
            Console.WriteLine("  " + T("Rules run: ", "Geprüfte Regeln: ") + string.Join("; ", result.RulesChecked));
        Console.WriteLine();
        return result.IsValid;

        void Section(string title, List<Finding> findings)
        {
            if (findings.Count == 0) return;
            Console.WriteLine($"  {title}: {findings.Count}");
            foreach (var group in findings.GroupBy(f => (f.RuleId, f.Message)))
            {
                Console.WriteLine($"    {group.Key.RuleId}  {Tidy(group.Key.Message)}");
                if ((german ? group.First().HintGerman : group.First().Hint) is { } hint)
                    Console.WriteLine("      " + T("What to do: ", "Was tun: ") + hint);
                foreach (var f in group.Take(MaxPerRule))
                    if (f.Location is { Length: > 0 } || f.Line is not null)
                        Console.WriteLine("      " + T("at ", "bei ") + (f.Line is { } line ? T("line ", "Zeile ") + line + " " : "") + ShortPath(f.Location));
                if (group.Count() > MaxPerRule)
                    Console.WriteLine("      " + T($"and {group.Count() - MaxPerRule} more places", $"und {group.Count() - MaxPerRule} weitere Stellen"));
            }
        }
    }

    private static string? RuleSetFor(string? profile) =>
        profile is null ? null
        : profile.Contains("urn:factur-x.eu:1p0:", StringComparison.Ordinal) ? FacturXRules.Current.Id
        : profile == PeppolRules.BillingProfile ? "peppol-3.0.22"
        : profile.Contains("urn.cpro.gouv.fr:1p0:extended-ctc-fr", StringComparison.Ordinal) ? "fr-ctc-1.4.0.04"
        : null;

    private static string Tidy(string message) =>
        string.Join(' ', message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // /Q{urn:...}Invoice[1]/Q{urn:...}ID[1] is exact but hard to read.
    private static string ShortPath(string? path)
    {
        if (path is null) return "";
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < path.Length; i++)
        {
            if (path[i] == 'Q' && i + 1 < path.Length && path[i + 1] == '{' && path.IndexOf('}', i) is var close and > 0) { i = close; continue; }
            sb.Append(path[i]);
        }
        return sb.Replace("[1]", "").ToString();
    }
}
