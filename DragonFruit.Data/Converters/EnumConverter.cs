// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Text;
using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Converters
{
    public static class EnumConverter
    {
        public static void WriteEnum<T>(StringBuilder destination, T value, EnumOption mode, string parameterName) where T : Enum
        {
            // flag combinations are written as "A, B", so the value needs escaping like any other
            destination.Append(parameterName).Append('=').Append(Uri.EscapeDataString(GetEnumValue(value, mode))).Append('&');
        }

        public static string GetEnumValue<T>(T value, EnumOption mode) where T : Enum
        {
            switch (mode)
            {
                case EnumOption.Numeric:
                    // ToString() converts underlying values to ints which can cause overflows
                    // "D" formatter doesn't have this issue
                    return value.ToString("D");

                case EnumOption.StringLower:
                    return value.ToString().ToLowerInvariant();

                case EnumOption.StringUpper:
                    return value.ToString().ToUpperInvariant();

                case EnumOption.None:
                default:
                    return value.ToString();
            }
        }
    }
}
