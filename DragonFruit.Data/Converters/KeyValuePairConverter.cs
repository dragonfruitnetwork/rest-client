// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections.Generic;
using System.Text;

namespace DragonFruit.Data.Converters
{
    public class KeyValuePairConverter
    {
        public static void WriteKeyValuePairs(StringBuilder destination, IEnumerable<KeyValuePair<string, string>> pairs)
        {
            if (pairs == null)
            {
                return;
            }

            foreach (var pair in pairs)
            {
                // a pair without a key or value can't be written, so is treated the same way as a null parameter
                if (pair.Key == null || pair.Value == null)
                {
                    continue;
                }

                AppendKey(destination, pair.Key);
                destination.Append('=').Append(Uri.EscapeDataString(pair.Value)).Append('&');
            }
        }

        // Escapes characters that would change how the pair is read or aren't valid in a query
        private static void AppendKey(StringBuilder destination, string key)
        {
            for (var i = 0; i < key.Length; i++)
            {
                var character = key[i];

                if (character > 0x7F)
                {
                    // non-ascii characters are escaped as a group
                    var start = i;

                    while (i + 1 < key.Length && key[i + 1] > 0x7F)
                    {
                        i++;
                    }

                    destination.Append(Uri.EscapeDataString(key.Substring(start, i - start + 1)));
                }
                else if (character <= 0x20 || character == 0x7F || character == '&' || character == '=' || character == '#' || character == '+')
                {
                    destination.Append(Uri.HexEscape(character));
                }
                else
                {
                    destination.Append(character);
                }
            }
        }
    }
}
