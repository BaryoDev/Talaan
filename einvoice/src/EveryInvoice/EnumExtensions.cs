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
// Changed for EveryInvoice: numeric codes are not mistaken for the position of an enum member and keep their number if they are in no list, Unknown is neither read nor written.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;


namespace s2industries.ZUGFeRD
{
    internal static class EnumExtensions
    {
        internal static string EnumToString<T>(this T value) where T : Enum
        {
            if (typeof(T) == typeof(Profile))
            {
                throw new InvalidOperationException("This method is not allowed for Profile enum. Please use Profile extension functions instead.");
            }

            if ((typeof(T) == typeof(CurrencyCodes) || typeof(T) == typeof(InvoiceType)) && (value.ToString() == UNKNOWN))
            {
                throw new UnsupportedException($"The {typeof(T).Name} of the invoice is not known. Set the right value before saving. InvoiceDescriptor.ReadProblems has the text that was in the file.");
            }

            // eventually use attribute value
            FieldInfo field = value.GetType().GetField(value.ToString());
            if (field != null)
            {
                // Prüft, ob das EnumStringValueAttribute gesetzt ist
                var attribute = field.GetCustomAttribute<EnumStringValueAttribute>();
                if (attribute != null)
                {
                    return attribute.Value;
                }
            }

            return value.ToString("g");
        } // !EnumToString()


        internal static string EnumToString<T>(this T? value) where T : struct, Enum
        {
            if (typeof(T) == typeof(Profile))
            {
                throw new InvalidOperationException("This method is not allowed for Profile enum. Please use Profile extension functions instead.");
            }

            if (!value.HasValue)
            {
                return String.Empty;
            }

            return EnumToString(value.Value);
        } // !EnumToString()


        internal static T IntToEnum<T>(this int value) where T : Enum
        {
            if (Enum.IsDefined(typeof(T), value))
            {
                return (T)Enum.ToObject(typeof(T), value);
            }
            else
            {
                return default;
            }
        } // !IntToEnum()

        internal static T StringToEnum<T>(this string value) where T : struct, Enum
        {
            T? result = StringToNullableEnum<T>(value);
            if (result.HasValue)
            {
                return result.Value;
            }
            else
            {
                return default;
            }
        } // !StringToEnum()


        private const string UNKNOWN = "Unknown";


        /// <summary>
        /// All codes of an enum. Some have thousands of them, reflection for each value would be slow.
        /// </summary>
        private static class Codes<T> where T : struct, Enum
        {
            internal static readonly Dictionary<string, T> Values = _GetValues();


            private static Dictionary<string, T> _GetValues()
            {
                Dictionary<string, T> retval = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
                List<FieldInfo> fields = typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.Name != UNKNOWN).ToList();

                // the codes first, "5" is not the sixth member of the list if the members have codes of their own
                bool hasCodes = false;
                foreach (FieldInfo field in fields)
                {
                    EnumStringValueAttribute attribute = field.GetCustomAttribute<EnumStringValueAttribute>();
                    if (attribute != null)
                    {
                        hasCodes = true;
                        foreach (string code in new[] { attribute.Value }.Concat(attribute.LegacyValues))
                        {
                            _Add(retval, code, field);
                        }
                    }
                }

                foreach (FieldInfo field in fields)
                {
                    _Add(retval, field.Name, field);
                    if (!hasCodes)
                    {
                        _Add(retval, Convert.ToInt64(field.GetValue(null)).ToString(CultureInfo.InvariantCulture), field);
                    }
                }

                return retval;
            } // !_GetValues()


            private static void _Add(Dictionary<string, T> values, string code, FieldInfo field)
            {
                if (!values.ContainsKey(code))
                {
                    values.Add(code, (T)field.GetValue(null));
                }
            } // !_Add()
        }


        internal static T? StringToNullableEnum<T>(this string value) where T : struct, Enum
        {
            value = value?.Trim();
            if (String.IsNullOrEmpty(value))
            {
                return null;
            }

            if (Codes<T>.Values.TryGetValue(value, out T result))
            {
                return result;
            }

            // A numeric code that is in no list stays visible as a number without a name, and is written back the same.
            // Not if the number belongs to another member, or if it would be written differently (0321).
            if (Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && (number > 0)
                && (number.ToString(CultureInfo.InvariantCulture) == value) && (Enum.GetUnderlyingType(typeof(T)) == typeof(int)) && !Enum.IsDefined(typeof(T), number))
            {
                return (T)Enum.ToObject(typeof(T), number);
            }
            return null;
        } // !StringToNullableEnum()


        internal static int EnumToInt<T>(this T value) where T : Enum
        {
            return (int)(object)value;
        } // !EnumToInt()


/*
        internal static string GetDescriptionAttribute<T>(this T value) where T : Enum
        {
            FieldInfo field = value.GetType().GetField(value.ToString());
            if (field == null)
            {
                return null;
            }
            DescriptionAttribute attribute = field.GetCustomAttribute<DescriptionAttribute>();
            return attribute?.Description;
        } // !GetDescriptionAttribute()


        internal static T FromDescription<T>(string code) where T : Enum
        {
            if (string.IsNullOrEmpty(code))
            {
                return default;
            }
            foreach (T value in Enum.GetValues(typeof(T)))
            {
                var description = value.GetDescriptionAttribute();
                if (description != null && description.Equals(code, StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }
            return default;
        } // !FromDescription()
        */


        internal static bool In<T>(this T? input, params T[] allowedValues) where T : struct, Enum
        {
            if (input == null)
            {
                return false;
            }

            return allowedValues.Contains(input.Value);
        } // !In()
    }
}
