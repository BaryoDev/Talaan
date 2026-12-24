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
// Changed for EveryInvoice: no NullReferenceException for damaged attachments; also finds invoices that are only in the list
// of embedded files or only have /EF /UF, refuses files with two different invoices, and selects one file if a PDF holds one invoice in several formats.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using static PdfSharp.Pdf.PdfDictionary;

namespace s2industries.ZUGFeRD.PDF
{
    internal class InvoiceDescriptorPdfLoader
    {
        internal static Task<InvoiceDescriptor> LoadAsync(Stream pdfStream)
        {
            InvoiceDescriptor result = _Load(pdfStream);
            return Task.FromResult(result);
        } // !LoadAsync()


        internal static Task<InvoiceDescriptor> LoadAsync(string pdfPath)
        {
            if (!File.Exists(pdfPath))
            {
                throw new FileNotFoundException("File not found", pdfPath);
            }

            using (var pdfStream = File.OpenRead(pdfPath))
            {                
                InvoiceDescriptor result = _Load(pdfStream);
                return Task.FromResult(result);
            }
        } // !LoadAsync()


        private static InvoiceDescriptor _Load(Stream pdfStream)
        {
            using (var pdfDocument = PdfReader.Open(pdfStream, PdfDocumentOpenMode.Import))
            {                
                return _LoadXml(pdfDocument);
            }
        } // !_Load()


        private static InvoiceDescriptor _LoadXml(PdfDocument document)
        {
            byte[] bytes = _FindInvoice(document);
            return (bytes == null) ? null : InvoiceDescriptor.Load(new MemoryStream(bytes, writable: false));
        } // !_LoadXml()


        private static byte[] _Decode(PdfStream stream)
        {
            byte[] bytes;
            if (stream.TryUnfilter())
            {
                bytes = stream.Value;
            }
            else
            {
                PdfSharp.Pdf.Filters.FlateDecode flate = new PdfSharp.Pdf.Filters.FlateDecode();
                bytes = flate.Decode(stream.Value, new PdfSharp.Pdf.Filters.FilterParms(null));
            }

            // UTF-8 BOM sauber entfernen
            if (bytes.Length >= 3 &&
                bytes[0] == 0xEF &&
                bytes[1] == 0xBB &&
                bytes[2] == 0xBF)
            {
                byte[] trimmed = new byte[bytes.Length - 3];
                Buffer.BlockCopy(bytes, 3, trimmed, 0, trimmed.Length);
                bytes = trimmed;
            }

            return bytes;
        } // !_Decode()


        private static readonly string[] _StandardNames = { "factur-x.xml", "zugferd-invoice.xml", "xrechnung.xml", "zugferd.xml" };
        private static readonly string[] _Relationships = { "Alternative", "Source", "Data" };
        private static readonly string[] _InvoiceRoots = { "CrossIndustryInvoice", "CrossIndustryDocument", "Invoice", "CreditNote" };
        private const int MAX_NAME_TREE_NODES = 10000;


        /// <summary>
        /// The invoice is the attachment with a standard name, or else an xml file with the root element of an invoice.
        /// EveryInvoice.Validation follows the same rules.
        /// </summary>
        /// <returns>null if there is no invoice</returns>
        /// <exception cref="UnsupportedException">There are two different invoices</exception>
        private static byte[] _FindInvoice(PdfDocument document)
        {
            List<KeyValuePair<string, PdfStream>> files = new List<KeyValuePair<string, PdfStream>>();
            Dictionary<PdfStream, string> relationships = new Dictionary<PdfStream, string>();
            foreach (PdfDictionary fileSpecification in _GetFileSpecifications(document))
            {
                PdfDictionary embeddedFiles = _Resolve(fileSpecification.Elements["/EF"]) as PdfDictionary;
                PdfStream stream = new[] { "/UF", "/F" }.Select(k => (_Resolve(embeddedFiles?.Elements[k]) as PdfDictionary)?.Stream).FirstOrDefault(s => s != null);
                string name = new[] { "/UF", "/F" }.Select(k => (_Resolve(fileSpecification.Elements[k]) as PdfString)?.Value).FirstOrDefault(n => !String.IsNullOrWhiteSpace(n));
                if ((stream != null) && (name != null) && !files.Any(f => ReferenceEquals(f.Value, stream)))
                {
                    files.Add(new KeyValuePair<string, PdfStream>(name.Substring(name.LastIndexOfAny(new[] { '/', '\\' }) + 1).Trim(), stream));
                    relationships[stream] = (_Resolve(fileSpecification.Elements["/AFRelationship"]) as PdfName)?.Value.TrimStart('/');
                }
            }

            List<EmbeddedFile> invoices = files.Where(f => _StandardNames.Contains(f.Key, StringComparer.OrdinalIgnoreCase))
                .Select(f => new EmbeddedFile(f.Key, relationships[f.Value], _Decode(f.Value))).ToList();
            if (invoices.Count == 0)
            {
                invoices = files.Where(f => f.Key.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    .Select(f => new EmbeddedFile(f.Key, relationships[f.Value], _Decode(f.Value))).Where(f => _IsInvoice(f.Content)).ToList();
            }

            if (invoices.Skip(1).Any(i => !i.Content.SequenceEqual(invoices[0].Content)))
            {
                return _SelectFormat(invoices)?.Content
                    ?? throw new UnsupportedException($"The PDF holds more than one invoice: {String.Join(", ", invoices.Select(i => i.Name))}.");
            }

            if ((invoices.Count == 0) && !document.Internals.Catalog.Elements.ContainsKey("/AF"))
            {
                throw new Exception("Could not find PDF Element AF containing ");
            }

            return invoices.Select(i => i.Content).FirstOrDefault();
        } // !_FindInvoice()


        private sealed class EmbeddedFile
        {
            internal EmbeddedFile(string name, string relationship, byte[] content)
            {
                int nameRank = Array.FindIndex(_StandardNames, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
                int relationshipRank = Array.IndexOf(_Relationships, relationship);
                Name = name;
                Content = content;
                NameRank = (nameRank < 0) ? _StandardNames.Length : nameRank;
                RelationshipRank = (relationshipRank < 0) ? _Relationships.Length : relationshipRank;
            }

            internal string Name { get; }
            internal byte[] Content { get; }
            internal int NameRank { get; }
            internal int RelationshipRank { get; }

            internal bool HasRankOf(EmbeddedFile other)
            {
                return (NameRank == other.NameRank) && (RelationshipRank == other.RelationshipRank);
            }
        }


        /// <summary>
        /// Some PDFs hold one invoice in several formats, for example ZUGFeRD 1.0 beside ZUGFeRD 2. A file with invoice
        /// lines is taken before one without, then the newest format, then the standard name and the relationship decide.
        /// </summary>
        /// <returns>null if they are different invoices, if that cannot be told, or if nothing puts one first</returns>
        private static EmbeddedFile _SelectFormat(List<EmbeddedFile> files)
        {
            List<KeyValuePair<EmbeddedFile, InvoiceIdentity>> invoices = new List<KeyValuePair<EmbeddedFile, InvoiceIdentity>>();
            foreach (EmbeddedFile file in files)
            {
                if (invoices.Any(i => i.Key.HasRankOf(file) && i.Key.Content.SequenceEqual(file.Content)))
                {
                    continue;
                }
                InvoiceIdentity identity = InvoiceIdentity.Read(file.Content);
                if ((identity == null) || (invoices.Any() && (identity.Key != invoices[0].Value.Key)))
                {
                    return null;
                }
                invoices.Add(new KeyValuePair<EmbeddedFile, InvoiceIdentity>(file, identity));
            }

            invoices = invoices.OrderByDescending(i => i.Value.HasLines).ThenByDescending(i => i.Value.Age).ThenBy(i => i.Key.NameRank).ThenBy(i => i.Key.RelationshipRank).ToList();
            return ((invoices[0].Value.HasLines == invoices[1].Value.HasLines) && (invoices[0].Value.Age == invoices[1].Value.Age) && invoices[0].Key.HasRankOf(invoices[1].Key)) ? null : invoices[0].Key;
        } // !_SelectFormat()


        private static bool _IsInvoice(byte[] xml)
        {
            try
            {
                using (XmlReader reader = XmlReader.Create(new MemoryStream(xml, writable: false), new XmlReaderSettings() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    return (reader.MoveToContent() == XmlNodeType.Element) && _InvoiceRoots.Contains(reader.LocalName);
                }
            }
            catch (Exception ex) when (ex is XmlException || ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        } // !_IsInvoice()


        /// <summary>The list of embedded files (/Names) and the associated files (/AF).</summary>
        private static IEnumerable<PdfDictionary> _GetFileSpecifications(PdfDocument document)
        {
            PdfDictionary catalog = document.Internals.Catalog;

            Stack<PdfItem> pending = new Stack<PdfItem>();
            HashSet<PdfItem> visited = new HashSet<PdfItem>();
            pending.Push((_Resolve(catalog.Elements["/Names"]) as PdfDictionary)?.Elements["/EmbeddedFiles"]);
            while ((pending.Count > 0) && (visited.Count < MAX_NAME_TREE_NODES))
            {
                PdfDictionary node = _Resolve(pending.Pop()) as PdfDictionary;
                if ((node == null) || !visited.Add(node))
                {
                    continue;
                }

                if (_Resolve(node.Elements["/Names"]) is PdfArray pairs) // name, file, name, file, ...
                {
                    for (int i = 1; i < pairs.Elements.Count; i += 2)
                    {
                        if (_Resolve(pairs.Elements[i]) is PdfDictionary file)
                        {
                            yield return file;
                        }
                    }
                }

                if (_Resolve(node.Elements["/Kids"]) is PdfArray kids)
                {
                    foreach (PdfItem kid in kids.Elements)
                    {
                        pending.Push(kid);
                    }
                }
            }

            if (_Resolve(catalog.Elements["/AF"]) is PdfArray associatedFiles)
            {
                foreach (PdfItem item in associatedFiles.Elements)
                {
                    if (_Resolve(item) is PdfDictionary file)
                    {
                        yield return file;
                    }
                }
            }
        } // !_GetFileSpecifications()


        private static PdfItem _Resolve(PdfItem item)
        {
            for (int i = 0; (i < 32) && (item is PdfReference reference); i++)
            {
                item = reference.Value;
            }
            return item;
        } // !_Resolve()
    }
}
