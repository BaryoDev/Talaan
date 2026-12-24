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
// Changed for EveryInvoice: culture independent dates, unrounded quantities, VAT category of comment lines, a file is only replaced after the invoice was written without errors.
using System.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace s2industries.ZUGFeRD
{
    internal abstract class IInvoiceDescriptorWriter
    {
        protected Dictionary<string, string> _Namespaces = new Dictionary<string, string>();
        /// <summary>Set at the beginning of Save(), never null.</summary>
        protected InvoiceFormatOptions _Options = new InvoiceFormatOptions();


        public abstract void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null);


        public void Save(InvoiceDescriptor descriptor, string filename, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
        {
            if (Validate(descriptor, true))
            {
                // First to memory. If the invoice cannot be written, a file that is already there stays as it is.
                using (MemoryStream ms = new MemoryStream())
                {
                    Save(descriptor, ms, format, options);
                    using (FileStream fs = new FileStream(filename, FileMode.Create, FileAccess.Write))
                    {
                        ms.WriteTo(fs);
                    }
                }
            }
        } // !Save()


        internal abstract bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true);


        protected void _WriteHeaderComments(ProfileAwareXmlTextWriter writer, InvoiceFormatOptions options)
        {
            if (options == null || writer == null)
            {
                return;
            }

            if (!options.IncludeXmlComments || options.XmlHeaderComments?.Count == 0)
            {
                return;
            }

            foreach (string comment in options.XmlHeaderComments)
            {
                if (!String.IsNullOrEmpty(comment))
                {
                    writer.WriteComment(comment);
                }
            }
        } // !_WriteHeaderComments()


        protected void _WriteComment(ProfileAwareXmlTextWriter writer, InvoiceFormatOptions options, string comment)
        {
            if ((writer == null) || (options == null) || String.IsNullOrEmpty(comment))
            {
                return;
            }

            if (!options.IncludeXmlComments)
            {
                return;
            }

            writer.WriteComment(comment);
        } // !_WriteComment()


        protected string _formatDecimal(decimal? value, int numDecimals = 2)
        {
            if (value == null)
            {
                return String.Empty;
            }

            return Math.Round(value.Value, numDecimals, MidpointRounding.AwayFromZero).ToString($"F{numDecimals}", CultureInfo.InvariantCulture);
        } // !_formatDecimal()


        /// <summary>
        /// The text of a payment term. If there is none, days and percentage take its place, so that they are not lost.
        /// For profiles without elements for them.
        /// </summary>
        protected string _GetPaymentTermDescription(PaymentTerms paymentTerms)
        {
            string structuredTerm = _GetStructuredPaymentTerm(paymentTerms);
            if ((structuredTerm == null) || String.IsNullOrWhiteSpace(paymentTerms.Description))
            {
                return structuredTerm ?? paymentTerms.Description;
            }
            return paymentTerms._HasOtherText ? (paymentTerms.Description + "\n" + structuredTerm) : paymentTerms.Description;
        } // !_GetPaymentTermDescription()


        /// <summary>
        /// Days and percentage of a payment term as text, null if they are not set. Used in XRechnung, which has one text for all terms.
        /// </summary>
        protected string _GetStructuredPaymentTerm(PaymentTerms paymentTerms)
        {
            if (!paymentTerms.PaymentTermsType.HasValue || !paymentTerms.DueDays.HasValue || !paymentTerms.Percentage.HasValue)
            {
                return null;
            }

            if (paymentTerms.PaymentTermsType == PaymentTermsType.Verzug)
            {
                // BR-DE-18: only cash discount has a structured form, a line "#VERZUG#..." is rejected
                return $"Verzugszinsen nach {paymentTerms.DueDays} Tagen: {_formatDecimal(paymentTerms.Percentage)} %" +
                    (paymentTerms.BaseAmount.HasValue ? $" auf {_formatDecimal(paymentTerms.BaseAmount)}" : "");
            }

            if (paymentTerms.PaymentTermsType != PaymentTermsType.Skonto)
            {
                return null; // a number that is no member of the enum
            }

            return $"#SKONTO#TAGE={paymentTerms.DueDays}#PROZENT={_formatDecimal(paymentTerms.Percentage)}" +
                (paymentTerms.BaseAmount.HasValue ? $"#BASISBETRAG={_formatDecimal(paymentTerms.BaseAmount)}" : "") + "#";
        } // !_GetStructuredPaymentTerm()


        /// <summary>
        /// Comment lines (AddTradeLineCommentItem()) carry the category "O" (not subject to VAT). EN 16931 forbids this category
        /// next to others and next to the seller's VAT identifier (BR-O-01, BR-O-02), so a single comment made the invoice invalid.
        /// A line without amount does not change any tax, thus it gets the category of the tax breakdown.
        /// </summary>
        /// <returns>The tax to write, null to write the tax of the line</returns>
        protected Tax _GetTaxOfCommentLine(InvoiceDescriptor descriptor, TradeLineItem tradeLineItem)
        {
            if ((tradeLineItem.TaxCategoryCode != TaxCategoryCodes.O) || (tradeLineItem.BilledQuantity != 0) ||
                (tradeLineItem.NetUnitPrice != 0) || (tradeLineItem.LineTotalAmount.GetValueOrDefault() != 0) ||
                !(tradeLineItem.AssociatedDocument?.Notes?.Count > 0))
            {
                return null;
            }

            List<Tax> taxes = descriptor.GetApplicableTradeTaxes();
            return taxes.Any(t => t.CategoryCode == TaxCategoryCodes.O) ? null : taxes.FirstOrDefault();
        } // !_GetTaxOfCommentLine()


        /// <summary>
        /// Same as _formatDecimal(), but a value that needs more decimals keeps them.
        /// Rounding a quantity breaks the calculation of the line amount (PEPPOL-EN16931-R120).
        /// </summary>
        protected string _formatDecimalKeepingPrecision(decimal value, int minNumDecimals)
        {
            if (Math.Round(value, minNumDecimals) == value)
            {
                return _formatDecimal(value, minNumDecimals);
            }

            return value.ToString("0.############################", CultureInfo.InvariantCulture);
        } // !_formatDecimalKeepingPrecision()


        /// <summary>
        /// Determines whether a VAT breakdown (BG-23) may carry a VAT exemption reason text (BT-120) or code (BT-121).
        /// EN 16931 forbids both for the categories listed below.
        /// </summary>
        protected static bool _AllowsTaxExemptionReason(TaxCategoryCodes? categoryCode)
        {
            switch (categoryCode)
            {
                case TaxCategoryCodes.S: // BR-S-10
                case TaxCategoryCodes.Z: // BR-Z-10
                case TaxCategoryCodes.L: // BR-AF-10 (IGIC)
                case TaxCategoryCodes.M: // BR-AG-10 (IPSI)
                    return false;
                default:
                    return true;
            }
        } // !_AllowsTaxExemptionReason()


        protected string _formatDate(DateTime date, bool formatAs102 = true, bool toUBLDate = false)
        {
            if (formatAs102)
            {
                return date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            }
            else
            {
                if (toUBLDate)
                    return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                return date.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            }
        } // !_formatDate()
    }
}
