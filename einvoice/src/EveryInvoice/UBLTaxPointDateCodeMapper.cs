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

namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// The tax point date code (BT-8) is taken from UNTDID 2475 in CII and from UNTDID 2005 in UBL.
    /// </summary>
    internal static class UBLTaxPointDateCodeMapper
    {
        internal static string Map(DateTypeCodes code)
        {
            switch (code)
            {
                case DateTypeCodes.InvoiceDate: return "3";
                case DateTypeCodes.DeliveryDate: return "35";
                case DateTypeCodes.PaymentDate: return "432";
                default: return null;
            }
        } // !Map()


        internal static DateTypeCodes? Map(string code)
        {
            switch (code?.Trim())
            {
                case "3": return DateTypeCodes.InvoiceDate;
                case "35": return DateTypeCodes.DeliveryDate;
                case "432": return DateTypeCodes.PaymentDate;
                default: return null;
            }
        } // !Map()
    }
}
