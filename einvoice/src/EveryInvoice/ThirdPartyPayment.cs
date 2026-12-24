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
namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// A payment that the seller collects for somebody else, BG-DEX-09 of the XRechnung extension
    /// </summary>
    public class ThirdPartyPayment
    {
        /// <summary>
        /// Type of the payment, BT-DEX-001
        /// </summary>
        public string Type { get; set; }

        /// <summary>
        /// Amount including VAT in the currency of the invoice, part of the amount due. BT-DEX-002
        /// </summary>
        public decimal Amount { get; set; }

        /// <summary>
        /// Description, BT-DEX-003
        /// </summary>
        public string Description { get; set; }
    }
}
