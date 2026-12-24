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
// Changed for Resibo: numbers and dates that cannot be read are reported and never guessed; codes are read here.
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.XPath;

namespace s2industries.ZUGFeRD
{
    internal class XmlUtils
    {
        internal static bool NodeExists(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null)
        {
            if (node == null)
            {
                return false;
            }
            try
            {
                return node.SelectSingleNode(xpath, nsmgr) != null;
            }
            catch (XPathException)
            {
                return false;
            }
            catch
            {
                throw;
            };
        } // !NodeExists()


        internal static bool NodeAsBool(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, bool defaultValue = true)
        {
            if (node == null)
            {
                return defaultValue;
            }

            string value = NodeAsString(node, xpath, nsmgr);
            if (value == String.Empty)
            {
                return defaultValue;
            }
            else
            {
                if (value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) || (value.Trim() == "1"))
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
        } // !NodeAsBool()


        internal static string NodeAsString(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, string defaultValue = "")
        {
            if (node == null)
            {
                return defaultValue;
            }

            try
            {
                XmlNode selectedNode = node.SelectSingleNode(xpath, nsmgr);
                if (selectedNode == null)
                {
                    return defaultValue;
                }
                else
                {
                    return selectedNode.InnerText;
                }
            }
            catch (XPathException)
            {
                return defaultValue;
            }
            catch
            {
                throw;
            };
        } // NodeAsString()


        internal static int NodeAsInt(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, int defaultValue = 0)
        {
            if (node == null)
            {
                return defaultValue;
            }

            decimal? value = NodeAsDecimal(node, xpath, nsmgr);
            if (!value.HasValue)
            {
                return defaultValue;
            }

            if ((value.Value != Math.Truncate(value.Value)) || (Math.Abs(value.Value) > Int32.MaxValue))
            {
                XmlNode selectedNode = _SelectNode(node, xpath, nsmgr);
                ReadContext.AddProblem(selectedNode, selectedNode.InnerText, "Not a whole number");
                return defaultValue;
            }

            return (int)value.Value;
        } // !NodeAsInt()


        /// <summary>
        ///  reads the value from given xpath and interprets the value as decimal
        /// </summary>
        internal static decimal? NodeAsDecimal(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, decimal? defaultValue = default(decimal?))
        {
            if (node == null)
            {
                return defaultValue;
            }

            XmlNode selectedNode = _SelectNode(node, xpath, nsmgr);
            if (String.IsNullOrWhiteSpace(selectedNode?.InnerText))
            {
                return defaultValue;
            }

            if (TryParseDecimal(selectedNode.InnerText, out decimal retval))
            {
                return retval;
            }

            ReadContext.AddProblem(selectedNode, selectedNode.InnerText, "Not a number");
            return defaultValue;
        } // !NodeAsDecimal()


        /// <summary>
        /// Only a sign, digits and a decimal point. "1,50" is neither 150 nor 1.50, and "(12)" is not -12.
        /// </summary>
        internal static bool TryParseDecimal(string text, out decimal value)
        {
            return Decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                CultureInfo.InvariantCulture, out value);
        } // !TryParseDecimal()


        /// <summary>
        /// Reads a code. Returns null if there is none, and also if the code is not known. That one is reported.
        /// </summary>
        internal static T? NodeAsCode<T>(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null) where T : struct, Enum
        {
            XmlNode selectedNode = _SelectNode(node, xpath, nsmgr);
            string text = selectedNode?.InnerText;
            T? retval = EnumExtensions.StringToNullableEnum<T>(text);
            if (!retval.HasValue && !String.IsNullOrWhiteSpace(text))
            {
                ReadContext.AddProblem(selectedNode, text, "Unknown code");
            }
            return retval;
        } // !NodeAsCode()


        /// <summary>
        /// Reads a code that every invoice has. Returns the given value for unknown if the code is missing or not known.
        /// </summary>
        internal static T NodeAsMandatoryCode<T>(XmlNode node, string xpath, XmlNamespaceManager nsmgr, T unknown) where T : struct, Enum
        {
            T? retval = NodeAsCode<T>(node, xpath, nsmgr);
            if (!retval.HasValue && String.IsNullOrWhiteSpace(_SelectNode(node, xpath, nsmgr)?.InnerText))
            {
                ReadContext.AddProblem(node, "", "Missing", xpath.Substring(xpath.LastIndexOf('/') + 1));
            }
            return retval ?? unknown;
        } // !NodeAsMandatoryCode()


        /// <summary>
        /// Reads the scheme of a tax number in CII. Some programs write VAT instead of VA.
        /// </summary>
        internal static TaxRegistrationSchemeID NodeAsTaxRegistrationScheme(XmlNode node, string xpath, XmlNamespaceManager nsmgr)
        {
            return _SelectNode(node, xpath, nsmgr)?.InnerText.Trim() == "VAT"
                ? TaxRegistrationSchemeID.VA
                : NodeAsMandatoryCode(node, xpath, nsmgr, TaxRegistrationSchemeID.Unknown);
        } // !NodeAsTaxRegistrationScheme()


        /// <summary>
        /// Reads the scheme of an electronic address. Withdrawn codes such as 9958 keep their number, so that the address is not lost.
        /// </summary>
        internal static ElectronicAddressSchemeIdentifiers? NodeAsElectronicAddressScheme(XmlNode node, string xpath, XmlNamespaceManager nsmgr)
        {
            ElectronicAddressSchemeIdentifiers? retval = NodeAsCode<ElectronicAddressSchemeIdentifiers>(node, xpath, nsmgr);
            string text = _SelectNode(node, xpath, nsmgr)?.InnerText.Trim();
            if (!retval.HasValue && (text?.Length == 4) && (text[0] != '0') && text.All(c => (c >= '0') && (c <= '9')))
            {
                return (ElectronicAddressSchemeIdentifiers)Int32.Parse(text, CultureInfo.InvariantCulture);
            }
            return retval;
        } // !NodeAsElectronicAddressScheme()


        /// <summary>
        /// Reads the currency of an amount. Without one the currency of the document applies.
        /// </summary>
        internal static CurrencyCodes NodeAsCurrency(XmlNode node, string xpath, XmlNamespaceManager nsmgr)
        {
            CurrencyCodes? retval = NodeAsCode<CurrencyCodes>(node, xpath, nsmgr);
            if (retval.HasValue)
            {
                return retval.Value;
            }
            return String.IsNullOrWhiteSpace(_SelectNode(node, xpath, nsmgr)?.InnerText) ? ReadContext.GetCurrency(node) : CurrencyCodes.Unknown;
        } // !NodeAsCurrency()


        /// <summary>
        /// Reads base64. Returns null if there is no content or if it cannot be decoded, the latter is reported.
        /// </summary>
        internal static byte[] NodeAsBytes(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null)
        {
            XmlNode selectedNode = _SelectNode(node, xpath, nsmgr);
            if (String.IsNullOrWhiteSpace(selectedNode?.InnerText))
            {
                return null;
            }

            try
            {
                return Convert.FromBase64String(selectedNode.InnerText);
            }
            catch (FormatException)
            {
                ReadContext.AddProblem(selectedNode, selectedNode.InnerText, "Not base64");
                return null;
            }
        } // !NodeAsBytes()


        private static XmlNode _SelectNode(XmlNode node, string xpath, XmlNamespaceManager nsmgr)
        {
            try
            {
                return node?.SelectSingleNode(xpath, nsmgr);
            }
            catch (XPathException)
            {
                return null;
            }
        } // !_SelectNode()


        /// <summary>
        ///  reads the value from given xpath and interprets the value as date time
        /// </summary>
        internal static DateTime? NodeAsDateTime(XmlNode node, string xpath, XmlNamespaceManager nsmgr = null, DateTime? defaultValue = null)
        {
            if (node == null)
            {
                return defaultValue;
            }

            string format = String.Empty;
            XmlNode dateNode = node.SelectSingleNode(xpath, nsmgr);
            if (dateNode == null)
            {
                return defaultValue;
            }

            if (((XmlElement)dateNode).HasAttribute("format"))
            {
                format = dateNode.Attributes["format"].InnerText;
            }

            string rawValue = dateNode.InnerText;

            if (String.IsNullOrWhiteSpace(rawValue)) // we have to deal with real-life ZUGFeRD files :(
            {
                return null;
            }

            DateTime? retval = _ParseDateTime(rawValue.Trim(), format);
            if (!retval.HasValue)
            {
                ReadContext.AddProblem(dateNode, rawValue, "Not a date" + (format.Length > 0 ? $" in format {format}" : ""));
            }
            return retval;
        } // !NodeAsDateTime()


        // The time zone of a date is of no interest here. 2026-01-31Z is that day, wherever the invoice is read.
        private static readonly Regex _IsoDate = new Regex(@"^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2})(?::(\d{2})(?:\.\d+)?)?)?(?:Z|[+-]\d{2}:\d{2})?$", RegexOptions.CultureInvariant | RegexOptions.ECMAScript);
        private static readonly Regex _CompactDate = new Regex(@"^(\d{4})(\d{2})(\d{2})(?:(\d{2})(\d{2})(\d{2})?)?$", RegexOptions.CultureInvariant | RegexOptions.ECMAScript);
        private static readonly Regex _YearAndPart = new Regex(@"^(\d{4})(\d{2})$", RegexOptions.CultureInvariant | RegexOptions.ECMAScript);


        private static DateTime? _ParseDateTime(string text, string format)
        {
            Match match;
            if (format == "610" || format == "616") // yyyyMM, yyyyWW
            {
                match = _YearAndPart.Match(text);
                if (!match.Success)
                {
                    return null;
                }

                int year = _Number(match.Groups[1]), part = _Number(match.Groups[2]);
                return (format == "610") ? _safeCreateDateTime(year, part, 1, 0, 0, 0) : _firstDayOfWeek(year, part);
            }

            match = _CompactDate.Match(text);
            if (!match.Success)
            {
                match = _IsoDate.Match(text);
            }
            if (!match.Success)
            {
                return null;
            }

            return _safeCreateDateTime(_Number(match.Groups[1]), _Number(match.Groups[2]), _Number(match.Groups[3]), _Number(match.Groups[4]), _Number(match.Groups[5]), _Number(match.Groups[6]));
        } // !_ParseDateTime()


        private static int _Number(Group group)
        {
            return group.Success ? Int32.Parse(group.Value, CultureInfo.InvariantCulture) : 0;
        } // !_Number()


        private static DateTime? _firstDayOfWeek(int year, int week)
        {
            if ((year < 1) || (year > 9998) || (week < 1) || (week > 53))
            {
                return null;
            }

            // code from https://capens.net/content/get-first-day-given-week-iso-8601
            DateTime jan4 = new DateTime(year, 1, 4, 0, 0, 0, DateTimeKind.Unspecified);
            DateTime day = jan4.AddDays((week - 1) * 7); // get a day in the requested week
            int dayOfWeek = ((int)day.DayOfWeek + 6) % 7; // get day of week, with [mon = 0 ... sun = 6] instead of [sun = 0 ... sat = 6]
            if ((day.Year == 1) && (day.DayOfYear <= dayOfWeek))
            {
                return null;
            }
            DateTime monday = day.AddDays(-dayOfWeek);
            // An ISO week belongs to the year of its Thursday. Week 53 of 2024 is not a week of 2024.
            return (monday.AddDays(3).Year == year) ? monday : (DateTime?)null;
        } // !_firstDayOfWeek()


        private static DateTime? _safeCreateDateTime(int year, int month, int day, int hour, int minute, int second)
        {
            if ((year < 1) || (month < 1) || (month > 12) || (day < 1) || (day > DateTime.DaysInMonth(year, month)) || (hour > 23) || (minute > 59) || (second > 59))
            {
                return null;
            }
            return new DateTime(year, month, day, hour, minute, second);
        } // !_safeCreateDateTime()
    }
}
