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

namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// A value of an invoice file that could not be read. The property is empty, 0 or Unknown then. A numeric code that is in no list keeps its number.
    /// </summary>
    public sealed class ReadProblem
    {
        internal ReadProblem(string path, string rawText, string reason)
        {
            Path = path;
            RawText = rawText;
            Reason = reason;
        } // !ReadProblem()


        /// <summary>Place of the value, e.g. /rsm:CrossIndustryInvoice/rsm:ExchangedDocument/ram:TypeCode</summary>
        public string Path { get; }

        /// <summary>The text as it is in the file, empty if the value is missing</summary>
        public string RawText { get; }

        /// <summary>Why it could not be read</summary>
        public string Reason { get; }


        public override string ToString()
        {
            return $"{Path}: '{RawText}': {Reason}";
        } // !ToString()
    }


    /// <summary>
    /// Thrown by the strict variants of InvoiceDescriptor.Load() if a value could not be read.
    /// </summary>
    public class InvoiceReadException : Exception
    {
        public InvoiceReadException(IReadOnlyList<ReadProblem> problems)
            : base("The invoice has values that cannot be read. " + String.Join("; ", problems.Take(5)) + (problems.Count > 5 ? $"; and {problems.Count - 5} more" : ""))
        {
            Problems = problems;
        } // !InvoiceReadException()


        public IReadOnlyList<ReadProblem> Problems { get; }
    }
}
