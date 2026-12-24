using System.Text;
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

/// <summary>
/// Produces named outputs in a fixed order. The test runs both versions side by side and compares the bytes.
/// An exception is an output too: type and message must be the same.
/// </summary>
public static class Runner
{
    private static readonly Profile[] Profiles = Enum.GetValues(typeof(Profile)).Cast<Profile>().ToArray();

    private static readonly (ZUGFeRDVersion Version, ZUGFeRDFormats Format)[] Targets =
    {
        (ZUGFeRDVersion.Version1, ZUGFeRDFormats.CII),
        (ZUGFeRDVersion.Version20, ZUGFeRDFormats.CII),
        (ZUGFeRDVersion.Version23, ZUGFeRDFormats.CII),
        (ZUGFeRDVersion.Version23, ZUGFeRDFormats.UBL)
    };

    public static IEnumerable<string> ScenarioNames()
    {
        return Scenarios.All().Select(s => s.Key);
    }

    /// <summary>All scenarios in all versions, profiles, formats and options; each result is read back.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromScenarios()
    {
        foreach (KeyValuePair<string, Func<InvoiceDescriptor>> scenario in Scenarios.All())
        {
            foreach (KeyValuePair<string, byte[]> output in AllTargets(scenario.Key, scenario.Value, true, true))
            {
                yield return output;
            }
        }
    }

    public static IEnumerable<KeyValuePair<string, byte[]>> FromRandom(int firstSeed, int count)
    {
        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            int current = seed;
            // Outside of Capture: a mistake in the generator must not pass as "the same exception on both sides".
            RandomInvoice.Create(current);
            foreach (KeyValuePair<string, byte[]> output in AllTargets("random-" + seed, () => RandomInvoice.Create(current), seed % 5 == 0, false))
            {
                yield return output;
            }
        }
    }

    /// <summary>Invoices that differ from a full, valid one in a single property, and full ones without a random part.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromPropertyWalk()
    {
        foreach (PropertyWalk.Step step in PropertyWalk.Changes().Concat(PropertyWalk.Removals()))
        {
            foreach (KeyValuePair<string, byte[]> output in AllTargets((step.Value == null ? "without|" : "with|") + step.Base + "|" + step.Path, step.Build, false, false))
            {
                yield return output;
            }
        }
        for (int seed = 0; seed < 80; seed++)
        {
            int current = seed;
            foreach (KeyValuePair<string, byte[]> output in AllTargets("subset|" + seed, () => PropertyWalk.Subset(current), true, false))
            {
                yield return output;
            }
        }
        foreach (PropertyWalk.Step step in PropertyWalk.Additions())
        {
            foreach (KeyValuePair<string, byte[]> output in AllTargets("add|" + step.Base + "|" + step.Path, step.Build, true, false))
            {
                yield return output;
            }
        }
    }

    /// <summary>Loads every file, dumps what was read and writes it again.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromFiles(IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            string name = Path.GetFileName(Path.GetDirectoryName(file)) + "/" + Path.GetFileName(file);
            bool isPdf = file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
            Func<InvoiceDescriptor> load = () => isPdf ? InvoicePdfProcessor.LoadFromPdf(file) : InvoiceDescriptor.Load(file);

            yield return Capture(name + "|load", () => Encoding.UTF8.GetBytes(Dump.Of(load())));
            if (!isPdf)
            {
                yield return Capture(name + "|version", () => Encoding.UTF8.GetBytes(InvoiceDescriptor.GetVersion(file).ToString()));
            }

            InvoiceDescriptor loaded = null;
            try
            {
                loaded = load();
            }
            catch (Exception)
            {
                // Already compared above.
            }
            if (loaded != null)
            {
                foreach (KeyValuePair<string, byte[]> output in AllTargets(name, load, false, false))
                {
                    yield return output;
                }
            }
        }
    }

    private static readonly (ZUGFeRDVersion, Profile, ZUGFeRDFormats)[] FullFormats =
    {
        (ZUGFeRDVersion.Version1, Profile.Extended, ZUGFeRDFormats.CII), (ZUGFeRDVersion.Version20, Profile.Extended, ZUGFeRDFormats.CII),
        (ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII), (ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL)
    };

    /// <summary>Documents with every code, for CodeWalk.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromCodes()
    {
        foreach ((ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format) in FullFormats)
        {
            yield return new KeyValuePair<string, byte[]>(version + "." + format, Save(Scenarios.Everything(), version, profile, format, null));
        }
    }

    /// <summary>Invoices with values that are no codes, in the formats that have all codes.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromUndefinedCodes()
    {
        foreach (KeyValuePair<string, Func<InvoiceDescriptor>> invoice in CodeWalk.Undefined())
        {
            foreach ((ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format) in FullFormats)
            {
                yield return Capture("code|" + invoice.Key + "|" + version + "|" + profile + "|" + format, () => Save(invoice.Value(), version, profile, format, null));
            }
        }
    }

    /// <summary>What the reader returns for each file.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromDamagedFiles(IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            yield return Capture(Path.GetFileName(file) + "|load", () => Encoding.UTF8.GetBytes(Dump.Of(InvoiceDescriptor.Load(file))));
        }
    }

    /// <summary>Lookups that callers use directly: enum codes, validation, totals.</summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromHelpers()
    {
        foreach (KeyValuePair<string, Func<InvoiceDescriptor>> scenario in Scenarios.All())
        {
            foreach ((ZUGFeRDVersion version, ZUGFeRDFormats _) in Targets.Take(3))
            {
                yield return Capture("validate|" + scenario.Key + "|" + version, () =>
                {
                    ValidationResult result = InvoiceValidator.Validate(scenario.Value(), version);
                    return Encoding.UTF8.GetBytes(result.IsValid + "\n" + string.Join("\n", result.Messages));
                });
            }
        }
    }

    /// <summary>
    /// PDF bytes hold dates and random ids, so the invoice inside is compared: it must be the one that Save writes.
    /// What Save writes is compared by <see cref="FromScenarios"/>.
    /// </summary>
    public static IEnumerable<KeyValuePair<string, byte[]>> FromPdf(string sourcePdf)
    {
        foreach (string name in new[] { "standard", "allowances", "references", "attachments" })
        {
            Func<InvoiceDescriptor> build = Scenarios.All().First(s => s.Key == name).Value;
            foreach ((ZUGFeRDVersion version, ZUGFeRDFormats format) in Targets)
            {
                foreach (Profile profile in Profiles)
                {
                    yield return Capture("pdf|" + name + "|" + version + "|" + profile + "|" + format, () =>
                    {
                        using MemoryStream target = new MemoryStream();
                        using (FileStream source = File.OpenRead(sourcePdf))
                        {
                            InvoicePdfProcessor.SaveToPdf(target, version, profile, format, source, build());
                        }
                        target.Position = 0;
                        string inside = Dump.Of(InvoicePdfProcessor.LoadFromPdf(target));
                        string saved = Dump.Of(InvoiceDescriptor.Load(new MemoryStream(Save(build(), version, profile, format, null))));
                        return Encoding.UTF8.GetBytes(inside == saved ? "same invoice as written by Save" : inside);
                    });
                }
            }
        }
    }

    public static void ExportPdf(string folder, string sourcePdf)
    {
        Directory.CreateDirectory(folder);
        foreach ((ZUGFeRDVersion version, Profile profile) in new[]
                 {
                     (ZUGFeRDVersion.Version1, Profile.Comfort), (ZUGFeRDVersion.Version20, Profile.Comfort), (ZUGFeRDVersion.Version23, Profile.Minimum),
                     (ZUGFeRDVersion.Version23, Profile.Comfort), (ZUGFeRDVersion.Version23, Profile.Extended), (ZUGFeRDVersion.Version23, Profile.XRechnung)
                 })
        {
            string target = Path.Combine(folder, Path.GetFileNameWithoutExtension(sourcePdf).Replace(' ', '_') + "." + version + "." + profile + ".pdf");
            InvoicePdfProcessor.SaveToPdf(target, version, profile, ZUGFeRDFormats.CII, sourcePdf, Scenarios.All().First(s => s.Key == "standard").Value());
        }
    }

    /// <summary>Writes the scenarios to a folder for the external checkers.</summary>
    public static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (KeyValuePair<string, Func<InvoiceDescriptor>> scenario in Scenarios.All())
        {
            foreach ((ZUGFeRDVersion version, ZUGFeRDFormats format) in Targets)
            {
                foreach (Profile profile in Profiles)
                {
                    try
                    {
                        byte[] data = Save(scenario.Value(), version, profile, format, null);
                        File.WriteAllBytes(Path.Combine(folder, scenario.Key + "." + version + "." + profile + "." + format + ".xml"), data);
                    }
                    catch (Exception ex) when (ex is UnsupportedException || ex.Message.StartsWith("Unsupported profile", StringComparison.Ordinal))
                    {
                        // Not every version knows every profile.
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine(scenario.Key + " " + version + " " + profile + " " + format + ": " + ex.GetType().Name + " " + ex.Message);
                    }
                }
            }
        }
    }

    private static IEnumerable<KeyValuePair<string, byte[]>> AllTargets(string name, Func<InvoiceDescriptor> build, bool readBack, bool unsupportedToo)
    {
        foreach ((ZUGFeRDVersion version, ZUGFeRDFormats format) in Targets)
        {
            foreach (Profile profile in Profiles)
            {
                if (!unsupportedToo && !IsSupported(version, profile, format))
                {
                    continue;
                }
                string prefix = name + "|" + version + "|" + profile + "|" + format;
                KeyValuePair<string, byte[]> plain = Capture(prefix, () => Save(build(), version, profile, format, null));
                yield return plain;

                InvoiceFormatOptions options = InvoiceOptionsBuilder.Create()
                    .EnableXmlComments().AddHeaderXmlComment("Kommentar").AutomaticallyCleanInvalidCharacters().Build();
                yield return Capture(prefix + "|options", () => Save(build(), version, profile, format, options));

                if (readBack)
                {
                    yield return new KeyValuePair<string, byte[]>(prefix + "|read", IsError(plain.Value) ? new byte[0] : Read(plain.Value));
                }
            }
        }
    }

    /// <summary>Reads a document of either version. Both readers get the same bytes.</summary>
    public static byte[] Read(byte[] document)
    {
        return Capture("read", () => Encoding.UTF8.GetBytes(Dump.Of(InvoiceDescriptor.Load(new MemoryStream(document))))).Value;
    }

    private static bool IsSupported(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        if (format == ZUGFeRDFormats.UBL)
        {
            return profile == Profile.XRechnung;
        }
        switch (version)
        {
            case ZUGFeRDVersion.Version1:
                return profile == Profile.Basic || profile == Profile.Comfort || profile == Profile.Extended;
            case ZUGFeRDVersion.Version20:
                return profile != Profile.XRechnung && profile != Profile.XRechnung1 && profile != Profile.EReporting && profile != Profile.Unknown;
            default:
                return profile != Profile.Unknown;
        }
    }

    private static byte[] Save(InvoiceDescriptor invoice, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, InvoiceFormatOptions options)
    {
        using MemoryStream stream = new MemoryStream();
        invoice.Save(stream, version, profile, format, options);
        return stream.ToArray();
    }

    private static bool IsError(byte[] output)
    {
        return Encoding.UTF8.GetString(output, 0, Math.Min(output.Length, 9)) == "EXCEPTION";
    }

    private static KeyValuePair<string, byte[]> Capture(string name, Func<byte[]> run)
    {
        try
        {
            return new KeyValuePair<string, byte[]>(name, run());
        }
        catch (Exception ex)
        {
            return new KeyValuePair<string, byte[]>(name, Encoding.UTF8.GetBytes("EXCEPTION " + ex.GetType().FullName + ": " + ex.Message));
        }
    }
}
