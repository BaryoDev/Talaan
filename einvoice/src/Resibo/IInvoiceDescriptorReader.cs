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
// Changed for Resibo: hardened xml loading (no DTD, no external entities, limits for depth and size), file handles closed on errors.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.XPath;

namespace s2industries.ZUGFeRD
{
    internal abstract class IInvoiceDescriptorReader
    {
        protected Dictionary<string, string> _Namespaces = new Dictionary<string, string>();
        public abstract InvoiceDescriptor Load(Stream stream);
        public abstract bool IsReadableByThisReaderVersion(Stream stream);


        public InvoiceDescriptor Load(string filename)
        {
            if (!System.IO.File.Exists(filename))
            {
                throw new FileNotFoundException();
            }

            using (Stream fs = new FileStream(filename, FileMode.Open, FileAccess.Read))
            {
                return Load(fs);
            }
        } // !Load()


        public bool IsReadableByThisReaderVersion(string filename)
        {
            if (!System.IO.File.Exists(filename))
            {
                throw new FileNotFoundException();
            }

            using (Stream fs = new FileStream(filename, FileMode.Open, FileAccess.Read))
            {
                return IsReadableByThisReaderVersion(fs);
            }
        } // !IsReadableByThisReaderVersion()


        protected static bool _HasStructuredPaymentTerms(string text)
        {
            return text.Contains("#SKONTO#") || text.Contains("#VERZUG#");
        } // !_HasStructuredPaymentTerms()


        /// <summary>
        /// Reads the payment terms of XRechnung (BT-20), one text with lines such as
        /// #SKONTO#TAGE=14#PROZENT=2.00#BASISBETRAG=252.94#
        /// </summary>
        /// <returns>One item for each such line, the first one has the remaining text and the due date</returns>
        protected static List<PaymentTerms> _ParseStructuredPaymentTerms(string text, DateTime? dueDate)
        {
            List<PaymentTerms> retval = new List<PaymentTerms>();
            List<string> description = new List<string>();

            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l.Length > 0))
            {
                if (!line.StartsWith("#SKONTO#") && !line.StartsWith("#VERZUG#"))
                {
                    description.Add(line);
                    continue;
                }

                PaymentTerms term = new PaymentTerms();
                string[] parts = line.Split('#'); // [0] empty, [1] SKONTO/VERZUG, [2] TAGE=, [3] PROZENT=, [4] empty or BASISBETRAG=
                if (parts.Length >= 4)
                {
                    if (parts[1] == "SKONTO")
                    {
                        term.PaymentTermsType = PaymentTermsType.Skonto;
                    }
                    else if (parts[1] == "VERZUG")
                    {
                        term.PaymentTermsType = PaymentTermsType.Verzug;
                    }

                    if (parts[2].StartsWith("TAGE=") && int.TryParse(parts[2].Substring(5), out int dueDays))
                    {
                        term.DueDays = dueDays;
                    }

                    if (parts[3].StartsWith("PROZENT=") && decimal.TryParse(parts[3].Substring(8), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal percentage))
                    {
                        term.Percentage = percentage;
                    }

                    if ((parts.Length > 4) && parts[4].StartsWith("BASISBETRAG=") && decimal.TryParse(parts[4].Substring(12), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal baseAmount))
                    {
                        term.BaseAmount = baseAmount;
                    }
                }

                retval.Add(term);
            }

            if (retval.Count == 0)
            {
                retval.Add(new PaymentTerms());
            }
            retval[0].Description = String.Join("\r\n", description);
            retval[0].DueDate = dueDate;
            return retval;
        } // !_ParseStructuredPaymentTerms()


        /// <summary>
        /// Loads the xml document of an invoice. Invoices come from strangers, so the document must not
        /// reference anything outside of itself and must not be able to exhaust stack or memory.
        /// </summary>
        /// <exception cref="XmlException">The xml is broken, contains a DTD or exceeds the limits</exception>
        protected static XmlDocument _LoadXmlDocument(Stream stream)
        {
            if (stream.CanSeek && (stream.Length - stream.Position > MAX_DOCUMENT_BYTES))
            {
                throw new XmlException($"The invoice is larger than {MAX_DOCUMENT_BYTES} bytes.");
            }

            XmlDocument doc = new XmlDocument() { XmlResolver = null };
            using (LimitedXmlReader reader = new LimitedXmlReader(stream, doc.NameTable))
            {
                doc.Load(reader);
            }
            return doc;
        } // !_LoadXmlDocument()


        private const long MAX_DOCUMENT_BYTES = 512L * 1024 * 1024;


        /// <summary>
        /// XmlDocument reads with the same settings, except for DTDs and the nesting limit.
        /// </summary>
        private sealed class LimitedXmlReader : XmlTextReader
        {
            // Real invoices have about 15 levels, plus one for each level of UBL sub lines.
            private const int MAX_DEPTH = 256;

            public LimitedXmlReader(Stream stream, XmlNameTable nameTable) : base(stream, nameTable)
            {
                this.DtdProcessing = DtdProcessing.Prohibit;
                this.XmlResolver = null;
                this.WhitespaceHandling = WhitespaceHandling.Significant;
            }

            public override bool Read()
            {
                bool retval = base.Read();
                if (this.Depth > MAX_DEPTH)
                {
                    throw new XmlException($"The invoice has more than {MAX_DEPTH} nested xml elements.");
                }
                return retval;
            }

            // The stream belongs to the caller.
            public override void Close()
            {
            }
        } // !LimitedXmlReader


        /*
        protected XmlNamespaceManager _GenerateNamespaceManagerFromNode(XmlNode node)
        {
            XmlNamespaceManager nsmgr = new XmlNamespaceManager(node.OwnerDocument.NameTable);
            foreach (XmlAttribute attr in node.Attributes)
            {
                if (attr.Prefix == "xmlns")
                {
                    nsmgr.AddNamespace(attr.LocalName, attr.Value);
                }
                else if (attr.Name == "xmlns")
                {
                    nsmgr.AddNamespace(string.Empty, attr.Value);
                }
            }

            return nsmgr;
        } // !_GenerateNamespaceManagerFromNode()
        */

        //protected XmlNamespaceManager _CreateFixedNamespaceManager(XmlDocument doc)
        //{
        //    var nsmgr = new XmlNamespaceManager(doc.NameTable);

        //    var declared = new Dictionary<string, string>();

        //    // Alle deklarierten Namespaces aus dem Dokument einlesen
        //    if (doc.DocumentElement != null)
        //    {
        //        foreach (XmlAttribute attr in doc.DocumentElement.Attributes)
        //        {
        //            if (attr.Prefix == "xmlns")
        //            {
        //                declared[attr.LocalName] = attr.Value;
        //            }
        //            else if (attr.Name == "xmlns")
        //            {
        //                declared[string.Empty] = attr.Value;
        //            }
        //        }
        //    }

        //    // Factur-X / ZUGFeRD relevante Namespaces
        //    foreach(KeyValuePair<string,string> ns in _Namespaces)
        //    {
        //        _AddNamespaceIfExists(nsmgr, declared, ns.Key, ns.Value);
        //    }

        //    return nsmgr;
        //} // !_CreateFixedNamespaceManager()
        protected XmlNamespaceManager _CreateFixedNamespaceManager(XmlDocument doc)
        {
            var nsmgr = new XmlNamespaceManager(doc.NameTable);

            foreach (var ns in _Namespaces)
            {
                nsmgr.AddNamespace(ns.Key, ns.Value);
            }

            return nsmgr;
        }



        private void _AddNamespaceIfExists(XmlNamespaceManager mgr, Dictionary<string, string> declared, string prefix, string expectedUri)
        {
            // Prüfen, ob dieser Namespace im Dokument vorkommt
            bool exists = declared.Values.Contains(expectedUri);

            if (exists)
            {
                mgr.AddNamespace(prefix, expectedUri);
            }
        } //!_AddNamespaceIfExists()


        protected bool _IsReadableByThisReaderVersion(Stream stream, IList<string> validURIs)
        {
            long oldStreamPosition = stream.Position;
            stream.Position = 0;
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
            {
                string data = reader.ReadToEnd().Replace(" ", String.Empty);
                foreach (string validURI in validURIs)
                {
                    if (data.IndexOf(String.Format(">{0}<", validURI), StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        stream.Position = oldStreamPosition;
                        return true;
                    }
                }
            }

            stream.Position = oldStreamPosition;
            return false;
        } // !_IsReadableByThisReaderVersion()
    }
}
