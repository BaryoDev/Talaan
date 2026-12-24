/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 * 
 *   http://www.apache.org/licenses/LICENSE-2.0
 * 
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */
// Changed for Resibo: own application name, PDF/A-3b instead of an unfounded 3a claim, no claim for encrypted files, dates in UTC, bold and italic fonts, Liberation as replacement; see docs/differences-from-zugferd-csharp.md.
using PdfSharp.Diagnostics;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using System.Linq;
using System.Diagnostics;



namespace s2industries.ZUGFeRD.PDF
{
    internal class InvoiceDescriptorPdfSaver
    {
        internal static async Task SaveAsync(Stream targetStream, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, Stream pdfSourceStream, InvoiceDescriptor descriptor, string password = null)
        {
            if (pdfSourceStream == null)
            {
                throw new ArgumentNullException("Invalid pdfSourceStream");
            }

            if (descriptor == null)
            {
                throw new ArgumentNullException("Invalid invoiceDescriptor");
            }

            string invoiceFilename = _DetermineFilenameBasedOnVersionAndProfile(version, profile);

            MemoryStream xmlSourceStream = new MemoryStream();
            descriptor.Save(xmlSourceStream, version, profile, format);
            xmlSourceStream.Seek(0, SeekOrigin.Begin);

            byte[] outputDocumentBytes;

            try
            {
                outputDocumentBytes = _CreateFacturXBytes(pdfSourceStream, xmlSourceStream, version, profile, invoiceFilename, password: password);
            }
            catch (Exception ex)
            {
                throw new SaveFailedException(ex);
            }

            try
            {
                await targetStream
                    .WriteAsync(outputDocumentBytes, 0, outputDocumentBytes.Length)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                throw new SaveFailedException(ex);
            }
        } // !SaveAsync()


        internal static async Task SaveAsync(string targetPath, ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format, string pdfSourcePath, InvoiceDescriptor descriptor, string password = null)
        {
            if (!File.Exists(pdfSourcePath))
            {
                throw new FileNotFoundException("File not found", pdfSourcePath);
            }

            if (descriptor == null)
            {
                throw new ArgumentNullException("Invalid invoiceDescriptor");
            }

            using (FileStream pdfSourceStream = File.OpenRead(pdfSourcePath))
            using (MemoryStream targetStream = new MemoryStream())
            {
                await SaveAsync(targetStream, version, profile, format, pdfSourceStream, descriptor, password);
                targetStream.Seek(0, SeekOrigin.Begin);
                System.IO.File.WriteAllBytes(targetPath, targetStream.ToArray());
            }            
        } // !SaveAsync()


        private static byte[] _CreateFacturXBytes(Stream pdfStream, MemoryStream xmlStream, ZUGFeRDVersion version, Profile profile, string invoiceFilename, string documentTitle = null, string documentDescription = null, string password = null)
        {
            if (pdfStream == null)
            {
                throw new ArgumentNullException(nameof(pdfStream));
            }

            if (xmlStream == null)
            {
                throw new ArgumentNullException(nameof(xmlStream));
            }

            PdfDocument inputDocument;
            try
            {
                if (!String.IsNullOrWhiteSpace(password))
                {
                    inputDocument = PdfReader.Open(pdfStream, password, PdfDocumentOpenMode.Import);
                }
                else
                {
                    inputDocument = PdfReader.Open(pdfStream, PdfDocumentOpenMode.Import);
                }
            }
            catch (Exception ex)
            {
                throw new SaveFailedException(ex);
            }

            string safeDocumentTitle = "Invoice";
            if (!String.IsNullOrWhiteSpace(documentTitle))
            {
                safeDocumentTitle = documentTitle;
            }

            string safeDocumentDescription = "Invoice";
            if (!String.IsNullOrWhiteSpace(documentDescription))
            {
                safeDocumentDescription = documentDescription;
            }


            PdfDocument outputDocument = new PdfDocument();

            try
            {
                outputDocument.Options.ManualXmpGeneration = true;
            }
            catch (MissingMethodException ex)
            {
                throw new SaveFailedException("Please reference PDFsharp-extended. This fork of PDFsharp is required for PDF/A generation", ex);
            }

            if (!String.IsNullOrWhiteSpace(password))
            {
                outputDocument.SecuritySettings.UserPassword = password;
            }

            for (int i = 0; i < inputDocument.PageCount; i++)
            {
                outputDocument.AddPage(inputDocument.Pages[i]);
            }

            string xmlChecksum = string.Empty;
            byte[] xmlFileBytes = null;
            using (var md5 = MD5.Create())
            {                
                xmlStream.Seek(0, SeekOrigin.Begin);
                xmlFileBytes = new byte[xmlStream.Length];
                xmlStream.Read(xmlFileBytes, 0, (int)xmlStream.Length);

                xmlStream.Seek(0, SeekOrigin.Begin);
                var hashBytes = md5.ComputeHash(xmlStream);
                xmlChecksum = BitConverter.ToString(hashBytes).Replace("-", "").ToUpperInvariant();
            }

            var xmlFileEncodedBytes = PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(xmlFileBytes);

            PdfDictionary xmlParamsDict = new PdfDictionary();
            xmlParamsDict.Elements.Add("/CheckSum", new PdfLiteral($"<{xmlChecksum}>"));
            xmlParamsDict.Elements.Add("/ModDate", new PdfString(_FormatPdfDateTime(DateTime.UtcNow)));
            xmlParamsDict.Elements.Add("/Size", new PdfInteger(xmlFileBytes.Length));



            PdfDictionary fStreamDict = new PdfDictionary();
            fStreamDict.CreateStream(xmlFileEncodedBytes);
            fStreamDict.Elements.Add("/Filter", new PdfName("/FlateDecode"));
            fStreamDict.Elements.Add("/Type", new PdfName("/EmbeddedFile"));
            fStreamDict.Elements.Add("/Params", xmlParamsDict);
            fStreamDict.Elements.Add("/Subtype", new PdfName("/text/xml"));
            outputDocument.Internals.AddObject(fStreamDict);


            string relationship;
            switch (profile)
            {
                case Profile.Minimum:
                case Profile.BasicWL:
                    relationship = "Data";
                    break;
                default:
                    relationship = "Alternative";
                    break;
            };

            PdfDictionary af0Dict = new PdfDictionary();
            af0Dict.Elements.Add("/AFRelationship", new PdfName($"/{relationship}"));
            af0Dict.Elements.Add("/Desc", new PdfString("Factur-X XML file"));
            af0Dict.Elements.Add("/Type", new PdfName("/Filespec"));
            af0Dict.Elements.Add("/F", new PdfString(invoiceFilename));
            PdfDictionary af1Dict = new PdfDictionary();
            af1Dict.Elements.Add("/F", fStreamDict.Reference);
            af1Dict.Elements.Add("/UF", fStreamDict.Reference);

            af0Dict.Elements.Add("/EF", af1Dict);
            af0Dict.Elements.Add("/UF", new PdfString(invoiceFilename));
            outputDocument.Internals.AddObject(af0Dict);

            var afPdfArray = new PdfArray();
            afPdfArray.Elements.Add(af0Dict.Reference);
            outputDocument.Internals.AddObject(afPdfArray);
            outputDocument.Internals.Catalog.Elements.Add("/AF", afPdfArray.Reference);


            var dateTimeNow = DateTime.UtcNow;
            var conformanceLevelName = profile.GetXMPName();

            string xmpVersion;            
            switch (version)
            {
                case ZUGFeRDVersion.Version1:
                    xmpVersion = "1.0";
                    break;
                case ZUGFeRDVersion.Version20:
                    xmpVersion = "2p0";
                    break;
                case ZUGFeRDVersion.Version23:
                    xmpVersion = (profile == Profile.XRechnung) ? "3.0" : "1.0"; // ZUGFeRD 2.3 = Factur-X 1.0
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(version), "Unknown version");
            }

            var metadataResource = "";
            switch (version)
            {
                case ZUGFeRDVersion.Version1: metadataResource = "s2industries.ZUGFeRD.PDF.Resources.PdfMetadataTemplate-1.0.xml"; break;
                case ZUGFeRDVersion.Version20: metadataResource = "s2industries.ZUGFeRD.PDF.Resources.PdfMetadataTemplate-2.0.xml"; break;
                case ZUGFeRDVersion.Version23: metadataResource = "s2industries.ZUGFeRD.PDF.Resources.PdfMetadataTemplate-2.3.xml"; break;
            }

            string pdfMetadataTemplate = System.Text.Encoding.UTF8.GetString(_LoadEmbeddedResource(metadataResource)).TrimStart('\uFEFF');
            var xmpmeta = pdfMetadataTemplate
                .Replace("{{InvoiceFilename}}", invoiceFilename)
                .Replace("{{CreationDate}}", _FormatXMPDateTime(dateTimeNow))
                .Replace("{{ModificationDate}}", _FormatXMPDateTime(dateTimeNow))
                .Replace("{{DocumentTitle}}", safeDocumentTitle)
                .Replace("{{Version}}", xmpVersion)
                .Replace("{{DocumentDescription}}", safeDocumentDescription)
                .Replace("{{ConformanceLevel}}", conformanceLevelName)
                .Replace("{{Application}}", _ApplicationName);

            if (!String.IsNullOrWhiteSpace(password))
            {
                // PDF/A does not allow encryption (ISO 19005-3, 6.1.3), so an encrypted file must not claim to be PDF/A.
                xmpmeta = _RemovePdfAIdentification(xmpmeta);
            }

            var metadataBytes = System.Text.Encoding.UTF8.GetBytes(xmpmeta);
            if (metadataBytes[metadataBytes.Length - 1] == 0x0A) // remove trailing EOL
            {
                var trimmedMetadataBytes = new byte[metadataBytes.Length - 1];
                Array.Copy(metadataBytes, trimmedMetadataBytes, trimmedMetadataBytes.Length); // remove eol marker
                metadataBytes = trimmedMetadataBytes;
            }
            

            //            var metadataEncodedBytes = PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(metadataBytes);

            PdfDictionary metadataDictionary = new PdfDictionary();

            metadataDictionary.CreateStream(metadataBytes);
        //    metadataDictionary.Elements.Add("/Filter", new PdfName("/FlateDecode"));
            metadataDictionary.Elements.Add("/Subtype", new PdfName("/XML"));
            metadataDictionary.Elements.Add("/Type", new PdfName("/Metadata"));

            outputDocument.Internals.AddObject(metadataDictionary);
            outputDocument.Internals.Catalog.Elements.Add("/Metadata", metadataDictionary.Reference);

            var namesPdfArray = new PdfArray();
            namesPdfArray.Elements.Add(new PdfString(invoiceFilename));
            namesPdfArray.Elements.Add(af0Dict.Reference);
            PdfDictionary embeddedFilesDict = new PdfDictionary();
            embeddedFilesDict.Elements.Add("/Names", namesPdfArray);
            PdfDictionary namesDict = new PdfDictionary();
            namesDict.Elements.Add("/EmbeddedFiles", embeddedFilesDict);
            outputDocument.Internals.Catalog.Elements.Add("/Names", namesDict);

            // Profile
            PdfDictionary rgbProfileDict = new PdfDictionary();
            rgbProfileDict.CreateStream(_LoadEmbeddedResource("s2industries.ZUGFeRD.PDF.Resources.sRGB-IEC61966-2.1.icc"));
            rgbProfileDict.Elements.Add("/N", new PdfInteger(3));
            outputDocument.Internals.AddObject(rgbProfileDict);

            PdfDictionary outputIntent0Dict = new PdfDictionary();
            outputIntent0Dict.Elements.Add("/DestOutputProfile", rgbProfileDict.Reference);
            outputIntent0Dict.Elements.Add("/OutputConditionIdentifier", new PdfString("sRGB IEC61966-2.1"));
            outputIntent0Dict.Elements.Add("/S", new PdfName("/GTS_PDFA1"));
            outputIntent0Dict.Elements.Add("/Type", new PdfName("/OutputIntent"));
            outputDocument.Internals.AddObject(outputIntent0Dict);

            var outputIntentsArray = new PdfArray();
            outputIntentsArray.Elements.Add(outputIntent0Dict.Reference);
            outputDocument.Internals.Catalog.Elements.Add("/OutputIntents", outputIntentsArray);
            outputDocument.Info.Creator = _ApplicationName;

            _EmbedFonts(outputDocument);

            MemoryStream memoryStream = new MemoryStream();
            try
            {
                outputDocument.Save(memoryStream);
            }
            catch (Exception ex)
            {
                throw new SaveFailedException(ex);
            }
            memoryStream.Seek(0, SeekOrigin.Begin);
            return memoryStream.ToArray();
        } // !_CreateFacturXBytes()


        private static readonly string _ApplicationName = typeof(InvoiceDescriptorPdfSaver).Assembly.GetName().Name;


        private static string _RemovePdfAIdentification(string xmpmeta)
        {
            const string endTag = "</rdf:Description>";
            int start = xmpmeta.IndexOf("<rdf:Description xmlns:pdfaid", StringComparison.Ordinal);
            int end = xmpmeta.IndexOf(endTag, start, StringComparison.Ordinal);
            return xmpmeta.Remove(start, end + endTag.Length - start);
        } // !_RemovePdfAIdentification()


        private static void _EmbedFonts(PdfDocument pdfDocument)
        {
            List<InstalledFont> installedFonts = FontInfoProvider.GetInstalledFonts();

            var postScriptToTrueTypeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Arial-BoldMT", "Arial Bold" },
                { "ArialMT", "Arial" },
                { "Times-Roman", "Times New Roman" },
                { "Courier-Bold", "Courier New" }
            };

            HashSet<int> processedDescriptors = new HashSet<int>();

            for (int pageIndex = 0; pageIndex < pdfDocument.PageCount; pageIndex++)
            {
                PdfPage page = pdfDocument.Pages[pageIndex];
                PdfDictionary resources = page.Resources;
                if (resources == null || !resources.Elements.ContainsKey("/Font"))
                {
                    continue;
                }

                PdfDictionary fonts = resources.Elements.GetDictionary("/Font");
                foreach (var fontKey in fonts.Elements.Keys)
                {
                    PdfDictionary font = fonts.Elements.GetDictionary(fontKey);
                    if (font == null)
                    {
                        continue;
                    }

                    PdfDictionary fontDescriptor = font.Elements.GetDictionary("/FontDescriptor");
                    if (fontDescriptor == null)
                    {
                        continue;
                    }

                    // skip if font data is already embedded
                    if (fontDescriptor.Elements.ContainsKey("/FontFile") ||
                        fontDescriptor.Elements.ContainsKey("/FontFile2") ||
                        fontDescriptor.Elements.ContainsKey("/FontFile3"))
                    {
                        continue;
                    }

                    // avoid processing the same descriptor referenced from multiple pages
                    if (fontDescriptor.Reference != null &&
                        !processedDescriptors.Add(fontDescriptor.Reference.ObjectNumber))
                    {
                        continue;
                    }

                    string baseFont = font.Elements.GetString("/BaseFont");
                    if (String.IsNullOrWhiteSpace(baseFont))
                    {
                        continue;
                    }

                    baseFont = baseFont.Split('+').Last();
                    _ExtractFontValues(baseFont, fonts, out string fontFamily, out _);

                    if (!installedFonts.Any(f => f.FamilyName.Equals(fontFamily, StringComparison.OrdinalIgnoreCase)) &&
                        postScriptToTrueTypeMap.TryGetValue(fontFamily, out string mapped))
                    {
                        fontFamily = mapped;
                    }

                    if (String.IsNullOrWhiteSpace(fontFamily))
                    {
                        continue;
                    }

                    // PostScript names have no blanks and can carry the style: TimesNewRomanPS-BoldMT
                    InstalledFont match = _FindInstalledFont(installedFonts, baseFont, fontFamily)
                        ?? _FindMetricCompatibleFont(installedFonts, baseFont);
                    if (match == null || !File.Exists(match.FilePath))
                    {
                        Debug.WriteLine("Could not find installed font file for '" + baseFont + "' (family: '" + fontFamily + "').");
                        continue;
                    }

                    try
                    {
                        byte[] fontFileBytes = File.ReadAllBytes(match.FilePath);
                        byte[] compressedBytes = PdfSharp.Pdf.Filters.Filtering.FlateDecode.Encode(fontFileBytes);

                        PdfDictionary fontFileStream = new PdfDictionary();
                        fontFileStream.CreateStream(compressedBytes);
                        fontFileStream.Elements.Add("/Filter", new PdfName("/FlateDecode"));
                        fontFileStream.Elements.Add("/Length1", new PdfInteger(fontFileBytes.Length));
                        pdfDocument.Internals.AddObject(fontFileStream);

                        fontDescriptor.Elements["/FontFile2"] = fontFileStream.Reference;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("Could not embed font '" + fontFamily + "' from '" + match.FilePath + "'. Exception: " + ex);
                    }
                }
            }
        }


        /// <summary>
        /// Finds the best matching installed font by trying the full font name first,
        /// then falling back to the base family name.
        /// </summary>
        private static InstalledFont _FindInstalledFont(List<InstalledFont> installedFonts, string baseFont, string fontFamily)
        {
            // try full name (e.g. "Arial Bold" from "Arial,Bold")
            string fullFontName = baseFont.TrimStart('/').Replace(',', ' ').Replace('-', ' ');
            return _FindByName(installedFonts, fullFontName)
                ?? _FindByName(installedFonts, fontFamily + _StyleOf(baseFont))
                ?? _FindByName(installedFonts, fontFamily);
        }


        /// <summary>
        /// The Liberation fonts have the same character widths as Arial, Times New Roman and Courier New
        /// and are the usual replacement on systems without these.
        /// </summary>
        private static InstalledFont _FindMetricCompatibleFont(List<InstalledFont> installedFonts, string baseFont)
        {
            string name = baseFont.TrimStart('/').Replace(" ", "");
            string family;
            if (name.StartsWith("Arial", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("ArialNarrow", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("ArialBlack", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("ArialUnicode", StringComparison.OrdinalIgnoreCase))
            {
                family = "Sans";
            }
            else if (name.StartsWith("TimesNewRoman", StringComparison.OrdinalIgnoreCase))
            {
                family = "Serif";
            }
            else if (name.StartsWith("CourierNew", StringComparison.OrdinalIgnoreCase))
            {
                family = "Mono";
            }
            else
            {
                return null;
            }

            string original = family == "Sans" ? "Arial" : (family == "Serif" ? "Times New Roman" : "Courier New");
            return _FindByName(installedFonts, original + _StyleOf(baseFont))
                ?? _FindByName(installedFonts, "Liberation " + family + _StyleOf(baseFont));
        }


        private static InstalledFont _FindByName(List<InstalledFont> installedFonts, string name)
        {
            return installedFonts.FirstOrDefault(f => f.FamilyName.Equals(name, StringComparison.OrdinalIgnoreCase));
        }


        /// <summary>The style as it appears at the end of a full font name, e.g. " Bold Italic".</summary>
        private static string _StyleOf(string baseFont)
        {
            bool bold = baseFont.IndexOf("bold", StringComparison.OrdinalIgnoreCase) > -1;
            bool italic = (baseFont.IndexOf("italic", StringComparison.OrdinalIgnoreCase) > -1) ||
                          (baseFont.IndexOf("oblique", StringComparison.OrdinalIgnoreCase) > -1);
            return (bold ? " Bold" : "") + (italic ? " Italic" : "");
        }

        private static List<XFont> _LoadFonts(PdfDocument pdfDocument)
        {
            IEnumerable<InstalledFont> availableFontFamilies = FontInfoProvider.GetInstalledFonts();

            List<XFont> retval = new List<XFont>();

         //   var fontManager = SKFontManager.Default;
          //  var availableFamilies = fontManager.FontFamilies;

            // Postscript to TrueType mapping as the PDF file contains the Postscript names of the font
            var postScriptToTrueTypeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Arial-BoldMT", "Arial Bold" },
                { "ArialMT", "Arial" },
                { "Times-Roman", "Times New Roman" },
                { "Courier-Bold", "Courier New" }
                // add more mappings here if needed
            };

            for (int pageIndex = 0; pageIndex < pdfDocument.PageCount; pageIndex++)
            {
                PdfPage page = pdfDocument.Pages[pageIndex];

                // Get the page's resources
                PdfDictionary resources = page.Resources;
                if (resources == null || !resources.Elements.ContainsKey("/Font"))
                {
                    continue;
                }

                PdfDictionary fonts = resources.Elements.GetDictionary("/Font");

                foreach (var fontNameInPdfFile in fonts.Elements.Keys)
                {
                    PdfDictionary font = fonts.Elements.GetDictionary(fontNameInPdfFile);
                    if (font == null)
                    {
                        continue;
                    }

                    string baseFont = font.Elements.GetString("/BaseFont").Split('+').Last();

                    _ExtractFontValues(baseFont, fonts, out string fontFamily, out XFontStyleEx fontStyle);

                    // bool existsInSystem = availableFamilies.Any(f => f.Equals(fontFamily, StringComparison.OrdinalIgnoreCase));
                    bool existsInSystem = availableFontFamilies.Any(f => f.FamilyName.Equals(fontFamily, StringComparison.OrdinalIgnoreCase));                                          


                    if (!existsInSystem && (postScriptToTrueTypeMap.TryGetValue(fontFamily, out string tempFontName)))
                    {
                        fontFamily = tempFontName;
                    }

                    if (String.IsNullOrWhiteSpace(fontFamily))
                    {
                        continue;
                    }

                    try
                    {
                        var embeddedFont = new XFont(fontFamily, 10, fontStyle);
                        retval.Add(embeddedFont);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Could not load font '{fontFamily}' with style '{fontStyle}'. Exception: {ex}");
                    }
                }
            }

            return retval;
        } // !_LoadFonts()


        private static void _ExtractFontValues(string baseFont, PdfDictionary fontDict, out string fontFamily, out XFontStyleEx fontStyle)
        {
            fontStyle = XFontStyleEx.Regular;

            // Split by comma or hyphen to detect styles
            string[] fontParts = baseFont.Split(new[] { ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (fontParts.Length > 0)
            {
                fontFamily = fontParts[0].TrimStart('/'); // Base font name (e.g., "Arial")
            }
            else
            {
                fontFamily = String.Empty;
            }

            if (fontParts.Length > 1)
            {
                string stylePart = fontParts[1].ToLower();
                if (stylePart.IndexOf("bold", StringComparison.OrdinalIgnoreCase) > -1)
                {
                    fontStyle |= XFontStyleEx.Bold;
                }

                if ((stylePart.IndexOf("italic", StringComparison.OrdinalIgnoreCase) > -1) ||
                    (stylePart.IndexOf("oblique", StringComparison.OrdinalIgnoreCase) > -1))
                {
                    fontStyle |= XFontStyleEx.Italic;
                }
            }

            // Check FontDescriptor flags (if available)
            if (fontDict.Elements.ContainsKey("/FontDescriptor"))
            {
                var fontDescriptor = fontDict.Elements.GetDictionary("/FontDescriptor");
                if (fontDescriptor.Elements.ContainsKey("/Flags"))
                {
                    int flags = fontDescriptor.Elements.GetInteger("/Flags");
                    if ((flags & 0x40000) != 0) fontStyle |= XFontStyleEx.Bold;   // Bold flag
                    if ((flags & 0x10) != 0) fontStyle |= XFontStyleEx.Italic; // Italic flag
                }
            }
        } // !_ExtractFontValues()


        private static string _DetermineFilenameBasedOnVersionAndProfile(ZUGFeRDVersion version, Profile profile)
        {
            if (version == ZUGFeRDVersion.Version1)
            {
                return "ZUGFeRD-invoice.xml";
            }
            else if (version == ZUGFeRDVersion.Version20)
            {
                return "zugferd-invoice.xml";
            }
            else
            {
                if ((profile == Profile.XRechnung1) || (profile == Profile.XRechnung))
                {
                    return "xrechnung.xml";
                }
            }

            return "factur-x.xml";
        } // !_DetermineFilenameBasedOnVersionAndProfile()


        private static string _FormatPdfDateTime(DateTime dateTime)
        {
            // Format the datetime according to the PDF specification, always in UTC
            return "D:" + dateTime.ToUniversalTime().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "+00'00'";
        } // !_FormatPdfDateTime()


        private static string _FormatXMPDateTime(DateTime dateTime)
        {
            return dateTime.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture) + "Z";
        } // !_FormatXMPDateTime()


        private static byte[] _LoadEmbeddedResource(string path)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(path))
            {
                if (stream == null)
                {
                    return null;
                }

                using (var memoryStream = new MemoryStream())
                {
                    stream.CopyTo(memoryStream);
                    return memoryStream.ToArray();
                }
            }
        } // !_LoadEmbeddedResource()
    }
}
