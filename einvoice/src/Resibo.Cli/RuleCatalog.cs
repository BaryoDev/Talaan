namespace Resibo.Cli;

/// <summary>Rule files that may not be redistributed, with their official addresses and hashes.</summary>
internal sealed record RuleCatalog(string Id, string Title, string Publisher, string Terms, string BaseUrl,
                                   IReadOnlyList<RuleCatalog.File> Files)
{
    /// <param name="Url">Address relative to the base address.</param>
    /// <param name="Path">Place below the rules folder.</param>
    /// <param name="Sha256">Hash of the official file, in lower case.</param>
    internal sealed record File(string Url, string Path, string Sha256);

    public bool IsPresent(string folder) => Files.All(f => System.IO.File.Exists(System.IO.Path.Combine(folder, f.Path)));

    private const string PeppolTerms = "OpenPeppol publishes these files for use in the Peppol network and states no licence "
        + "that allows others to pass them on. They stay on this computer; do not redistribute them.";

    public static IReadOnlyList<RuleCatalog> All { get; } = new RuleCatalog[]
    {
        new("peppol-3.0.22", "Peppol BIS Billing 3, release 3.0.22, validation rules", "OpenPeppol AISBL", PeppolTerms,
            "https://raw.githubusercontent.com/OpenPEPPOL/peppol-bis-invoice-3/38d693d71d28d813781323a6ca97324edcc4d239/rules/sch/", new File[]
            {
                new("CEN-EN16931-CII.sch", "peppol/3.0.22/sch/CEN-EN16931-CII.sch",
                    "54e0dc6d06cd7f17d268bb9696ff56f58d386ee28961c9bbef0a56718c400c89"),
                new("CEN-EN16931-UBL.sch", "peppol/3.0.22/sch/CEN-EN16931-UBL.sch",
                    "268d4f7a2688676695e6c69cba6fba69a6802604fee12cb544a6b30ff09555a3"),
                new("PEPPOL-EN16931-CII.sch", "peppol/3.0.22/sch/PEPPOL-EN16931-CII.sch",
                    "7678c3cd4a219095ef5d4f2ece17e5d447eb92655e57a7d52290b35acfdc9dd8"),
                new("PEPPOL-EN16931-UBL.sch", "peppol/3.0.22/sch/PEPPOL-EN16931-UBL.sch",
                    "f637444fab75a6da7e5004f94a6de8e71383ef5658dafe6c68925103b17ea148"),
            }),
        new("peppol-3.1.0", "Peppol BIS Billing 3, release 3.1.0, validation rules", "OpenPeppol AISBL", PeppolTerms,
            "https://raw.githubusercontent.com/OpenPEPPOL/peppol-bis-invoice-3/35f81dfd97a01043af84e4c546686fd6ff824877/rules/sch/", new File[]
            {
                new("CEN-EN16931-CII.sch", "peppol/3.1.0/sch/CEN-EN16931-CII.sch",
                    "df60ce9d46e2f1857cf94d94c2993359d01bf207acb3e3b5ad3e8ed22d9cd81d"),
                new("CEN-EN16931-UBL.sch", "peppol/3.1.0/sch/CEN-EN16931-UBL.sch",
                    "a292cf3f33688432e37aa66da1d03aaacb4eaecbdd8ad6040f30e6310d4634d5"),
                new("PEPPOL-EN16931-CII.sch", "peppol/3.1.0/sch/PEPPOL-EN16931-CII.sch",
                    "c59662cf01b1a770f65506aec04bd05b19e2687d402a2ad430b097ba8712d38e"),
                new("PEPPOL-EN16931-UBL.sch", "peppol/3.1.0/sch/PEPPOL-EN16931-UBL.sch",
                    "6436303f7a2c1a4bf5eddd5c89fb0c60e2d563cd725f2ab12b2fd5ad98680ad6"),
            }),
    };

    /// <summary>Sets that this tool cannot download by itself, with what to do instead.</summary>
    public static IReadOnlyDictionary<string, string> ByHand { get; } = new Dictionary<string, string>
    {
        ["fr-ctc-1.4.0.04"] = """
            Published by FNFE-MPE at https://github.com/fnfempe/France_RFE (release 1.4.0.04, commit
            97ba0f3d4ef2abed5780e9490d5c3a2be832ab1d). The repository says Apache-2.0, the headers of the rule
            files say EUPL; the two disagree, so the files are not part of this tool.
            Copy the folders UBL, CII and Factur-X, each with 1xsd and schematron, to
              {0}
            """,
        ["facturx-2.5.2"] = FacturX("2.5.2"),
        ["facturx-2.6"] = FacturX("2.6"),
        ["ubl.be-1.31"] = """
            The rules of the UBL.BE vendor format (GLOBALUBL.BE.sch, version 1.31) carry no licence. Belgian law
            asks for Peppol BIS Billing 3, not for this format: resibo rules fetch peppol-3.0.22.
            If you do need UBL.BE, put the file GLOBALUBL.BE.sch into
              {0}
            """,
    };

    /// <summary>Folder below the rules folder where such a set belongs.</summary>
    public static string FolderOf(string id) => id switch
    {
        "fr-ctc-1.4.0.04" => "fr",
        "facturx-2.5.2" => System.IO.Path.Combine("facturx", "2.5.2_1.09.2"),
        "facturx-2.6" => System.IO.Path.Combine("facturx", "2.6_1.10.0"),
        _ => System.IO.Path.Combine("be", id),
    };

    private static string FacturX(string version) => $$"""
        Published by FeRD (https://www.ferd-net.de) in the ZUGFeRD {{version}} package. The files
        carry no licence that allows others to pass them on.
        From that package put, for each profile (minimum, basicwl, basic, en16931, extended),
          the schema files into            {0}/xsd/<profile>/
          the .sch and _codedb.xml files into  {0}/schematron/
        """;
}
