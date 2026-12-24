namespace EveryInvoice.Cli;

/// <summary>Rule files that may not be redistributed, with their official addresses and hashes.</summary>
internal sealed record RuleCatalog(string Id, string Title, string Publisher, string Terms, string BaseUrl,
                                   IReadOnlyList<RuleCatalog.File> Files)
{
    /// <param name="Url">Address relative to the base address.</param>
    /// <param name="Path">Place below the rules folder.</param>
    /// <param name="Sha256">Hash of the official file, in lower case.</param>
    internal sealed record File(string Url, string Path, string Sha256);

    public bool IsPresent(string folder) => Files.All(f => System.IO.File.Exists(System.IO.Path.Combine(folder, f.Path)));

    private const string FrenchId = "fr-ctc-1.4.0.04";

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
        // Only the files that FrenchRules.Load reads. The UBL schemas come with everyinvoice.
        new(FrenchId, "French reform (XP Z12-012, flux 2), rules 1.4.0.04", "FNFE-MPE, https://github.com/fnfempe/France_RFE",
            "The repository is under the Apache License 2.0 (its LICENSE file is saved with the rules). The headers of the "
            + "rule files say \"European Union Public Licence (EUPL)\" instead. The two contradict each other and we have not "
            + "resolved that, so these files are not part of everyinvoice. Ask FNFE-MPE before you pass them on.",
            "https://raw.githubusercontent.com/fnfempe/France_RFE/97ba0f3d4ef2abed5780e9490d5c3a2be832ab1d/FNFE_RFE_INVOICE/", new File[]
            {
                French("LICENSE",
                    "c71d239df91726fc519c6eb72d318ec65820627232b2f796219e87dcf35d0ab4"),
                French("UBL/EN16931/schematron/EN16931-UBL-validation-preprocessed.sch",
                    "268d4f7a2688676695e6c69cba6fba69a6802604fee12cb544a6b30ff09555a3"),
                French("UBL/EN16931/schematron/BR-FR-Flux2-Schematron-UBL.sch",
                    "b680823df7a6704f7e97ed6125f30ce33ca1d8ca7391e0572f8fc9a77fbc5eaf"),
                French("UBL/EXTENDED-CTC-FR/schematron/EXTENDED-CTC-FR-UBL.sch",
                    "ba8f8f2611b950519cc1eb88698dec2b1dbf91f7495f55d4b682540f99e6077e"),
                French("CII/EN16931/schematron/EN16931-CII-validation-preprocessed.sch",
                    "54e0dc6d06cd7f17d268bb9696ff56f58d386ee28961c9bbef0a56718c400c89"),
                French("CII/EN16931/schematron/BR-FR-Flux2-Schematron-CII.sch",
                    "f31492eaa6ee5e0b8870128131a1ea2fce21a980d09897bcc386bc83a5e22cc5"),
                French("CII/EXTENDED-CTC-FR/schematron/EXTENDED-CTC-FR-CII.sch",
                    "768cd0610d163df37786984f9b9e52e466d1f987a427964161a7ab301ad41c7b"),
                French("CII/1xsd-CII_D22B_uncoupled/CrossIndustryInvoice_100pD22B.xsd",
                    "7be4b747f29e12634d269e5b456e1d58d7aece2817e23a2ea656bbf78afed80f"),
                French("CII/1xsd-CII_D22B_uncoupled/CrossIndustryInvoice_100pD22B_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd",
                    "bc85893ae92561a9a9a760d1d624f340694858ea9b760c9167598da8cc2abe39"),
                French("CII/1xsd-CII_D22B_uncoupled/CrossIndustryInvoice_100pD22B_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd",
                    "da59380415e1efe1032e0f787986961efd69c6689906747ed56fd4d17c4dfe61"),
                French("CII/1xsd-CII_D22B_uncoupled/CrossIndustryInvoice_100pD22B_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd",
                    "58acb786f7cab1d70bb179ec6ff3add2e57fdb55f1c3995d3e05887bd2d717a9"),
                French("Factur-X/BASICWL/schematron/FACTUR-X_BASIC-WL.sch",
                    "c32dd6eb4ef9c3e88772726ff86aca796476b719152edd6d95aa96ddb17a63f0"),
                French("Factur-X/BASICWL/schematron/FACTUR-X_BASIC-WL_codedb.xml",
                    "a34cd66dda00a9260368fa02dad97e966ded1c1ad100787a5318074328d20abb"),
                French("Factur-X/BASICWL/1xsd/Factur-X_BASICWL.xsd",
                    "6cd8f22081b659ebeb0a86a741ed454d1771460b822579a55b43f5f0cdd81356"),
                French("Factur-X/BASICWL/1xsd/Factur-X_1.09.2_BASICWL_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd",
                    "5d72dd3f0df511b2994ea41b199685f9cc538e9ce57d50c84d21988fe1455c6e"),
                French("Factur-X/BASICWL/1xsd/Factur-X_1.09.2_BASICWL_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd",
                    "17d5300dcb6d7c1d7ac70c4d28c89fd3b778abb820129ac320b9010d4dc6bed3"),
                French("Factur-X/BASICWL/1xsd/Factur-X_1.09.2_BASICWL_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd",
                    "2f4686c41172611f7fc2347a7103a12c01746da17a5f7eded53254ceeff2469f"),
                French("Factur-X/EXTENDED/schematron/FACTUR-X_EXTENDED.sch",
                    "fc1f7cfc1dae24f53be07ef142b2e2e64e4ac6b1b54d4d4b9d1c89815e74c800"),
                French("Factur-X/EXTENDED/schematron/FACTUR-X_EXTENDED_codedb.xml",
                    "6e23aedbba0e3b32b3b1211d145186193215f56f755201555306c42327e75fbc"),
                French("Factur-X/EXTENDED/1xsd/Factur-X_EXTENDED.xsd",
                    "2accff44dbdc405f38fd35d789ff5e6262396940356ed362009509cd024556c6"),
                French("Factur-X/EXTENDED/1xsd/Factur-X_1.09.2_EXTENDED_urn_un_unece_uncefact_data_standard_QualifiedDataType_100.xsd",
                    "ece13000d4f99c97ef09b909e9f8646d45415c46fd24d19d3c9b771c72ae2b34"),
                French("Factur-X/EXTENDED/1xsd/Factur-X_1.09.2_EXTENDED_urn_un_unece_uncefact_data_standard_ReusableAggregateBusinessInformationEntity_100.xsd",
                    "83cef3c48a6c83149733ffdced362e230e9ae482f62acdfb8c0fb3a919452fdb"),
                French("Factur-X/EXTENDED/1xsd/Factur-X_1.09.2_EXTENDED_urn_un_unece_uncefact_data_standard_UnqualifiedDataType_100.xsd",
                    "c6c9f7b3f36c821999f20d7b7fff30db64112bc7b2a8f132e3d048d859855d00"),
            }),
    };

    /// <summary>A set by its id, or "fr" for the French rules.</summary>
    public static RuleCatalog? Find(string id) => All.FirstOrDefault(c => c.Id == (id == "fr" ? FrenchId : id));

    private static File French(string path, string sha256) =>
        new(path == "LICENSE" ? "../LICENSE" : path, "fr/" + path, sha256);

    /// <summary>Sets that this tool cannot download by itself, with what to do instead.</summary>
    public static IReadOnlyDictionary<string, string> ByHand { get; } = new Dictionary<string, string>
    {
        ["ubl.be-1.31"] = """
            The rules of the UBL.BE vendor format (GLOBALUBL.BE.sch, version 1.31) carry no licence. Belgian law
            asks for Peppol BIS Billing 3, not for this format: everyinvoice rules fetch peppol-3.0.22.
            If you do need UBL.BE, put the file GLOBALUBL.BE.sch into
              {0}
            """,
    };

    /// <summary>Folder below the rules folder where such a set belongs.</summary>
    public static string FolderOf(string id) => System.IO.Path.Combine("be", id);
}
