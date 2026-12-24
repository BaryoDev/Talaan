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
// Changed for EveryInvoice: UseStrictProfiles() and UseExactUnitPrices().
using System;
using System.Collections.Generic;
using System.Text;

namespace s2industries.ZUGFeRD
{
    public sealed class InvoiceOptionsBuilder
    {
        private readonly InvoiceFormatOptions _options;

        private InvoiceOptionsBuilder()
        {
            _options = new InvoiceFormatOptions();
        } // !InvoiceOptionsBuilder()


        private InvoiceOptionsBuilder(InvoiceFormatOptions baseOptions)
        {
            _options = baseOptions?.Clone() ?? throw new ArgumentNullException(nameof(baseOptions));
        } // !InvoiceOptionsBuilder()


        public static InvoiceOptionsBuilder Create()
        {
            return new InvoiceOptionsBuilder();
        } // !Create()


        public static InvoiceOptionsBuilder From(InvoiceFormatOptions options)
        {
            return new InvoiceOptionsBuilder(options);
        } // !From()


        public static InvoiceOptionsBuilder CreateDefault()
        {
            return Create().UseRecommendedDefaults();
        } // !CreateDefault()


        public InvoiceFormatOptions Build()
        {
            return _options;
        } // !Build()


        public InvoiceOptionsBuilder EnableXmlComments(bool enable = true)
        {
            _options.IncludeXmlComments = enable;
            return this;
        } // !EnableXmlComments()


        public InvoiceOptionsBuilder AddHeaderXmlComment(List<string> comments)
        {
            _options.XmlHeaderComments.AddRange(comments);
            return this;
        } // !AddHeaderXmlComment()


        public InvoiceOptionsBuilder AddHeaderXmlComment(string comment)
        {
            if (string.IsNullOrWhiteSpace(comment))
            {
                return this;
            }
            _options.XmlHeaderComments.Add(comment);
            return this;
        } // !AddHeaderXmlComment()


        public InvoiceOptionsBuilder UseRecommendedDefaults()
        {
            return EnableXmlComments(false);
        } // !UseRecommendedDefaults()


        public InvoiceOptionsBuilder AutomaticallyCleanInvalidCharacters()
        {
            _options.AutomaticallyCleanInvalidCharacters = true;
            return this;
        } // !AutomaticallyCleanInvalidCharacters()


        /// <summary>
        /// Writes net price, gross price and price discount of a line with all their decimals. Without this option they are
        /// rounded to four decimals, as in ZUGFeRD-csharp. A price of 0.00321 becomes 0.0032 then.
        /// </summary>
        public InvoiceOptionsBuilder UseExactUnitPrices(bool enable = true)
        {
            _options.ExactUnitPrices = enable;
            return this;
        } // !UseExactUnitPrices()


        /// <summary>
        /// Follows the profile where the default keeps the output of ZUGFeRD-csharp:
        /// a contact has either a name or a department in Extended, Basic has no product characteristics,
        /// UBL has the GlobalID of the seller next to its ID, ZUGFeRD 2.0 has exemption codes in lower case,
        /// and CII has a gross price that equals the net price and the creditor identifier without a direct debit.
        /// </summary>
        public InvoiceOptionsBuilder UseStrictProfiles(bool enable = true)
        {
            _options.StrictProfiles = enable;
            return this;
        } // !UseStrictProfiles()
    }
}
