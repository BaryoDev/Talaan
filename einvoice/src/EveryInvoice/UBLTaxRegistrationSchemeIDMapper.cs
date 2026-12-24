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
// Changed for EveryInvoice: every scheme but VAT is a tax number.
using System;
using System.Collections.Generic;
using System.Text;

namespace s2industries.ZUGFeRD
{
    internal class UBLTaxRegistrationSchemeIDMapper
    {
        internal static TaxRegistrationSchemeID Map(string value)
        {
            if (String.IsNullOrWhiteSpace(value))
            {
                return TaxRegistrationSchemeID.Unknown;
            }
            else if (value.Trim().Equals("VAT", StringComparison.OrdinalIgnoreCase))
            {
                return TaxRegistrationSchemeID.VA;
            }
            else if (value.Trim().Equals("VA", StringComparison.OrdinalIgnoreCase))
            {
                return TaxRegistrationSchemeID.VA;
            }
            else
            {
                // EN 16931 binds every scheme but VAT to the tax number (BT-32), e.g. TAX in Norway.
                return TaxRegistrationSchemeID.FC;
            }
        } // !Map()


        internal static string Map(TaxRegistrationSchemeID type)
        {
            if (type == TaxRegistrationSchemeID.VA)
            {
                return "VAT";
            }
            else if (type == TaxRegistrationSchemeID.FC)
            {
                return "ID";
            }
            else
            {
                return type.EnumToString();
            }
        } // !Map()
    }
}
