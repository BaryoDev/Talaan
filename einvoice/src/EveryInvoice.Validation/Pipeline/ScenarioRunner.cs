namespace EveryInvoice.Validation.Pipeline;

/// <summary>
/// Runs the steps of a scenario in the order and with the consequences of the KoSIT validator:
/// format check first; no rules when it fails; a rule file that breaks off with an error rejects
/// the document but does not stop the next rule file.
/// </summary>
internal static class ScenarioRunner
{
    public static CheckResult Run(Scenario scenario, InvoiceDocument document, bool advisory)
    {
        var findings = new List<Finding>();
        var checkedRules = new List<RuleSetInfo>();
        var errors = new List<string>();

        var schemaValid = true;
        if (scenario.Schema is { } schema)
        {
            var formatErrors = schema.Value.Validate(document);
            schemaValid = formatErrors.Count == 0;
            findings.AddRange(advisory ? formatErrors.Select(f => f with { IsAdvisory = true }) : formatErrors);
            if (scenario.SchemaInfo is not null) checkedRules.Add(scenario.SchemaInfo);
        }

        if (scenario.Extra is { } extra)
        {
            findings.AddRange(extra(document));
            if (scenario.ExtraInfo is not null) checkedRules.Add(scenario.ExtraInfo);
        }

        if (schemaValid || scenario.SchematronAfterSchemaFailure || advisory)
        {
            foreach (var step in scenario.Schematrons)
            {
                var report = step.Validate(document);
                if (report.DynamicError is not null)
                {
                    errors.Add($"{step.Source} could not be completed: {report.DynamicError}");
                    continue;
                }
                checkedRules.Add(step.Info);
                foreach (var f in report.Findings)
                {
                    var id = string.IsNullOrEmpty(f.Id) ? "UNSPECIFIC" : f.Id!;
                    var severity = scenario.CustomLevels.TryGetValue(id, out var custom) ? custom : SeverityOf(f.Flag, f.Role);
                    var hint = Hints.For(id);
                    findings.Add(new Finding(id, severity, f.Message, f.Location, step.Source, f.Line)
                    {
                        IsAdvisory = advisory,
                        Hint = hint?.English,
                        HintGerman = hint?.German,
                    });
                }
            }
        }

        return new CheckResult
        {
            Scenario = scenario.Name,
            ProfileId = document.ProfileId,
            SchemaValid = schemaValid,
            Findings = findings,
            RulesChecked = checkedRules,
            Error = errors.Count == 0 ? null : string.Join(" ", errors),
            IsValid = schemaValid && errors.Count == 0 && !findings.Any(f => f.IsBlocking),
        };
    }

    /// <summary>
    /// The mapping of KoSIT's default-report.xsl: either attribute may carry the level, the more
    /// serious one wins, and an assert without a level counts as an error.
    /// </summary>
    public static Severity SeverityOf(string? flag, string? role)
    {
        bool Has(string level) => flag == level || role == level;
        if (Has("fatal")) return Severity.Fatal;
        if (Has("error")) return Severity.Error;
        if (Has("warning") || Has("warn")) return Severity.Warning;
        if (Has("information") || Has("info")) return Severity.Information;
        return Severity.Error;
    }
}
