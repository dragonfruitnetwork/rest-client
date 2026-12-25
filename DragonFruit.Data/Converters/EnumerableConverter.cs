// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Converters
{
    public static class EnumerableConverter
    {
        public const EnumerableOption DefaultOption = EnumerableOption.Concatenated;
        public const string DefaultSeparator = ",";

        /// <summary>
        /// Writes the provided <see cref="IEnumerable"/> to the <see cref="StringBuilder"/> using the specified <see cref="EnumerableOption"/>
        /// </summary>
        /// <param name="destination">The destination <see cref="StringBuilder"/></param>
        /// <param name="source">The source collection</param>
        /// <param name="mode">The <see cref="EnumerableOption"/> to use. If none provided, defaults to <see cref="EnumerableOption.Concatenated"/></param>
        /// <param name="parameterName">The name of the parameter to use when writing values to <see cref="destination"/></param>
        /// <param name="separator">The separator to use, if required.</param>
        public static void WriteEnumerable(StringBuilder destination, IEnumerable source, EnumerableOption? mode, string parameterName, string separator)
        {
            if (source == null)
            {
                return;
            }

            switch (mode ?? DefaultOption)
            {
                case EnumerableOption.Recursive:
                {
                    foreach (var item in source)
                    {
                        if (item != null)
                        {
                            destination.Append($"{parameterName}={Uri.EscapeDataString(FormatElement(item))}&");
                        }
                    }

                    break;
                }

                case EnumerableOption.Indexed:
                {
                    // null elements are skipped without consuming an index
                    var counter = 0;

                    foreach (var item in source)
                    {
                        if (item != null)
                        {
                            destination.Append($"{parameterName}[{counter++}]={Uri.EscapeDataString(FormatElement(item))}&");
                        }
                    }

                    break;
                }

                case EnumerableOption.Unordered:
                {
                    foreach (var item in source)
                    {
                        if (item != null)
                        {
                            destination.Append($"{parameterName}[]={Uri.EscapeDataString(FormatElement(item))}&");
                        }
                    }

                    break;
                }

                default:
                {
                    var hasValue = false;
                    destination.Append(parameterName).Append('=');

                    foreach (var item in source)
                    {
                        if (item == null)
                        {
                            continue;
                        }

                        if (hasValue)
                        {
                            destination.Append(separator ?? DefaultSeparator);
                        }

                        destination.Append(Uri.EscapeDataString(FormatElement(item)));
                        hasValue = true;
                    }

                    destination.Append('&');
                    break;
                }
            }
        }

        /// <summary>
        /// Produces a collection of <see cref="KeyValuePair{TKey,TValue}"/> from the provided <see cref="IEnumerable"/> using the specified <see cref="EnumerableOption"/>
        /// </summary>
        /// <param name="source">The <see cref="IEnumerable"/> to derive pairs from</param>
        /// <param name="mode">The <see cref="EnumerableOption"/> to use</param>
        /// <param name="parameterName">The name of the parameter to use</param>
        /// <param name="separator">The separator to use, if <see cref="mode"/> is set to Concatenated</param>
        /// <remarks>
        /// Values are returned as-is (not percent-encoded), as they're used in places where encoding doesn't apply (i.e. headers and multipart forms)
        /// </remarks>
        public static IEnumerable<KeyValuePair<string, string>> GetPairs(IEnumerable source, EnumerableOption? mode, string parameterName, string separator)
        {
            if (source == null)
            {
                yield break;
            }

            switch (mode ?? DefaultOption)
            {
                case EnumerableOption.Recursive:
                {
                    foreach (var item in source)
                    {
                        if (item != null)
                        {
                            yield return new KeyValuePair<string, string>(parameterName, FormatElement(item));
                        }
                    }

                    break;
                }

                case EnumerableOption.Indexed:
                {
                    // null elements are skipped without consuming an index
                    var counter = 0;

                    foreach (var item in source)
                    {
                        if (item != null)
                        {
                            yield return new KeyValuePair<string, string>($"{parameterName}[{counter++.ToString(CultureInfo.InvariantCulture)}]", FormatElement(item));
                        }
                    }

                    break;
                }

                case EnumerableOption.Unordered:
                {
                    foreach (var item in source)
                    {
                        if (item != null)
                        {
                            yield return new KeyValuePair<string, string>($"{parameterName}[]", FormatElement(item));
                        }
                    }

                    break;
                }

                default:
                {
                    var joinedValues = new StringBuilder();

                    foreach (var item in source)
                    {
                        if (item == null)
                        {
                            continue;
                        }

                        if (joinedValues.Length > 0)
                        {
                            joinedValues.Append(separator ?? DefaultSeparator);
                        }

                        joinedValues.Append(FormatElement(item));
                    }

                    yield return new KeyValuePair<string, string>(parameterName, joinedValues.ToString());
                    break;
                }
            }
        }

        private static string FormatElement(object item)
        {
            return Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }
}
