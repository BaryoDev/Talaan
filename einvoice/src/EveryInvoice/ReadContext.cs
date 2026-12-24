/*
 * Part of EveryInvoice, a continuation of ZUGFeRD-csharp.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;

namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// State of the Load() that runs in this thread: the problems so far and the currency of the document.
    /// The readers are synchronous, and their helpers are static.
    /// </summary>
    internal sealed class ReadContext
    {
        // An invoice with a million bad values must not fill the memory with messages.
        private const int MAX_PROBLEMS = 1000;
        private const int MAX_TEXT = 200;

        [ThreadStatic]
        private static ReadContext _Current;

        private readonly List<ReadProblem> _Problems = new List<ReadProblem>();
        private CurrencyCodes? _Currency;


        internal static InvoiceDescriptor Load(Func<InvoiceDescriptor> load, bool strict)
        {
            ReadContext before = _Current;
            ReadContext context = new ReadContext();
            _Current = context;
            try
            {
                InvoiceDescriptor retval = load();
                if (strict && (context._Problems.Count > 0))
                {
                    throw new InvoiceReadException(context._Problems.AsReadOnly());
                }
                retval.ReadProblems = context._Problems.AsReadOnly();
                return retval;
            }
            finally
            {
                _Current = before;
            }
        } // !Load()


        internal static void AddProblem(XmlNode node, string rawText, string reason, string missing = null)
        {
            if ((_Current != null) && (_Current._Problems.Count < MAX_PROBLEMS))
            {
                string path = _GetPath(node) + (missing == null ? "" : "/" + missing);
                if (_Current._Problems.Any(p => p.Path == path)) // read twice
                {
                    return;
                }
                _Current._Problems.Add(new ReadProblem(path, rawText.Length > MAX_TEXT ? rawText.Substring(0, MAX_TEXT) + "..." : rawText, reason));
            }
        } // !AddProblem()


        /// <summary>The currency of the document applies to all amounts without a currency of their own.</summary>
        internal static CurrencyCodes GetCurrency(XmlNode node)
        {
            CurrencyCodes? currency = _Current?._Currency;
            if (!currency.HasValue)
            {
                string code = node.OwnerDocument.SelectSingleNode("/*/*/*/*[local-name()='InvoiceCurrencyCode'] | /*/*[local-name()='DocumentCurrencyCode']")?.InnerText;
                currency = EnumExtensions.StringToNullableEnum<CurrencyCodes>(code) ?? CurrencyCodes.Unknown;
                if (_Current != null)
                {
                    _Current._Currency = currency;
                }
            }
            return currency.Value;
        } // !GetCurrency()


        private static string _GetPath(XmlNode node)
        {
            List<string> parts = new List<string>();
            for (XmlNode current = node; (current != null) && (current.NodeType != XmlNodeType.Document); current = (current as XmlAttribute)?.OwnerElement ?? current.ParentNode)
            {
                int position = 1, count = 1;
                if (current is XmlElement)
                {
                    for (XmlNode other = current.PreviousSibling; other != null; other = other.PreviousSibling)
                    {
                        if (other.Name == current.Name)
                        {
                            position++;
                            count++;
                        }
                    }
                    for (XmlNode other = current.NextSibling; (other != null) && (count == 1); other = other.NextSibling)
                    {
                        count += (other.Name == current.Name) ? 1 : 0;
                    }
                }
                parts.Add((current is XmlAttribute ? "@" : "") + current.Name + (count > 1 ? "[" + position + "]" : ""));
            }
            parts.Reverse();
            return "/" + String.Join("/", parts);
        } // !_GetPath()
    }
}
