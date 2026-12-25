// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DragonFruit.Data.Converters;
using DragonFruit.Data.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class ConverterTests
    {
        private const string DefaultParameterName = "property";

        [Theory]
        [InlineData(EnumOption.None, TestEnum.Option3, "Option3")]
        [InlineData(EnumOption.Numeric, TestEnum.Option1 | TestEnum.Option3, "3")]
        [InlineData(EnumOption.StringLower, TestEnum.Option1 | TestEnum.Option3, "option1%2C%20option3")]
        [InlineData(EnumOption.StringUpper, TestEnum.Option1 | TestEnum.Option3, "OPTION1%2C%20OPTION3")]
        public void TestEnumConverter(EnumOption mode, TestEnum input, string expectedOutput)
        {
            var builder = new StringBuilder();
            EnumConverter.WriteEnum(builder, input, mode, DefaultParameterName);

            if (builder.Length == 0)
            {
                Assert.Fail("Builder was empty");
            }

            builder.Length--; // remove the trailing &
            Assert.Equal($"{DefaultParameterName}={expectedOutput}", builder.ToString());
        }

        [Theory]
        [InlineData(EnumerableOption.Concatenated, $"{DefaultParameterName}=s1,s2,s3,a1,a2")]
        [InlineData(EnumerableOption.Recursive, $"{DefaultParameterName}=s1&{DefaultParameterName}=s2&{DefaultParameterName}=s3&{DefaultParameterName}=a1&{DefaultParameterName}=a2")]
        [InlineData(EnumerableOption.Unordered, $"{DefaultParameterName}[]=s1&{DefaultParameterName}[]=s2&{DefaultParameterName}[]=s3&{DefaultParameterName}[]=a1&{DefaultParameterName}[]=a2")]
        [InlineData(EnumerableOption.Indexed, $"{DefaultParameterName}[0]=s1&{DefaultParameterName}[1]=s2&{DefaultParameterName}[2]=s3&{DefaultParameterName}[3]=a1&{DefaultParameterName}[4]=a2")]
        public void TestEnumerableConverter(EnumerableOption mode, string expectedOutput)
        {
            var builder = new StringBuilder();
            var testData = new[] { "s1", "s2", "s3", "a1", "a2" };

            EnumerableConverter.WriteEnumerable(builder, testData, mode, DefaultParameterName, null);

            if (builder.Length == 0)
            {
                Assert.Fail("Builder was empty");
            }

            builder.Length--; // remove the trailing &
            Assert.Equal(expectedOutput, builder.ToString());

            // test getpairs method to ensure consistent outputs
            var resultPairs = expectedOutput.Split('&').Select(x =>
            {
                var segments = x.Split('=');
                return new KeyValuePair<string, string>(segments[0], segments[1]);
            });

            Assert.True(EnumerableConverter.GetPairs(testData, mode, DefaultParameterName, null).SequenceEqual(resultPairs));
        }

        [Fact]
        public void TestKeyValuePairConverter()
        {
            var pairs = new Dictionary<string, string>
            {
                ["user"] = "test",
                ["user_id"] = "494c0d6dad004a9d8c2d8f086c674a81",
                ["last_login"] = "2020-01-01T00:00:00Z"
            };

            var builder = new StringBuilder();
            KeyValuePairConverter.WriteKeyValuePairs(builder, pairs);

            if (builder.Length == 0)
            {
                Assert.Fail("Builder was empty");
            }

            builder.Length--; // remove the trailing &
            Assert.Equal("user=test&user_id=494c0d6dad004a9d8c2d8f086c674a81&last_login=2020-01-01T00%3A00%3A00Z", builder.ToString());
        }

        [Theory]
        [InlineData(EnumerableOption.Concatenated, "property=a,b")]
        [InlineData(EnumerableOption.Recursive, "property=a&property=b")]
        [InlineData(EnumerableOption.Unordered, "property[]=a&property[]=b")]
        [InlineData(EnumerableOption.Indexed, "property[0]=a&property[1]=b")]
        public void WriteEnumerable_NullElement_SkipsElement(EnumerableOption mode, string expected)
        {
            var builder = new StringBuilder();
            string[] values = ["a", null, "b"];

            EnumerableConverter.WriteEnumerable(builder, values, mode, DefaultParameterName, null);

            Assert.Equal($"{expected}&", builder.ToString());
        }

        [Fact]
        public void WriteEnumerable_NullCollection_WritesNothing()
        {
            var builder = new StringBuilder();

            EnumerableConverter.WriteEnumerable(builder, null, EnumerableOption.Recursive, DefaultParameterName, null);

            Assert.Equal(string.Empty, builder.ToString());
        }

        [Fact]
        public void WriteEnumerable_ValueWithReservedCharacters_EscapesValue()
        {
            var builder = new StringBuilder();
            string[] values = ["a b&c"];

            EnumerableConverter.WriteEnumerable(builder, values, EnumerableOption.Recursive, DefaultParameterName, null);

            Assert.Equal("property=a%20b%26c&", builder.ToString());
        }

        [Fact]
        public void WriteEnumerable_NonInvariantCulture_FormatsValuesUsingInvariantCulture()
        {
            var builder = new StringBuilder();
            double[] values = [1.5, 2.25];
            var originalCulture = CultureInfo.CurrentCulture;

            try
            {
                // german uses a comma as the decimal separator
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                EnumerableConverter.WriteEnumerable(builder, values, EnumerableOption.Concatenated, DefaultParameterName, ";");
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            Assert.Equal("property=1.5;2.25&", builder.ToString());
        }

        [Theory]
        [InlineData(EnumerableOption.Concatenated)]
        [InlineData(EnumerableOption.Recursive)]
        [InlineData(EnumerableOption.Unordered)]
        [InlineData(EnumerableOption.Indexed)]
        public void GetPairs_ValueWithReservedCharacters_ReturnsValueUnescaped(EnumerableOption mode)
        {
            string[] values = ["a b"];

            var pair = EnumerableConverter.GetPairs(values, mode, DefaultParameterName, null).Single();

            Assert.Equal("a b", pair.Value);
        }

        [Fact]
        public void GetPairs_NullElementInIndexedMode_KeepsIndexesContiguous()
        {
            string[] values = ["a", null, "b"];
            string[] expectedKeys = ["property[0]", "property[1]"];

            var keys = EnumerableConverter.GetPairs(values, EnumerableOption.Indexed, DefaultParameterName, null).Select(x => x.Key);

            Assert.Equal(expectedKeys, keys);
        }

        [Fact]
        public void WriteKeyValuePairs_NullValue_SkipsPair()
        {
            var builder = new StringBuilder();
            var pairs = new Dictionary<string, string>
            {
                ["first"] = "1",
                ["missing"] = null,
                ["last"] = "2"
            };

            KeyValuePairConverter.WriteKeyValuePairs(builder, pairs);

            Assert.Equal("first=1&last=2&", builder.ToString());
        }

        [Theory]
        [InlineData("a&b", "a%26b")]
        [InlineData("a=b", "a%3Db")]
        [InlineData("a b", "a%20b")]
        [InlineData("a+b", "a%2Bb")]
        [InlineData("filter[status]", "filter[status]")]
        [InlineData("already%20encoded", "already%20encoded")]
        public void WriteKeyValuePairs_Key_EscapesOnlyCharactersThatBreakThePair(string key, string expectedKey)
        {
            var builder = new StringBuilder();
            var pairs = new Dictionary<string, string> { [key] = "value" };

            KeyValuePairConverter.WriteKeyValuePairs(builder, pairs);

            Assert.Equal($"{expectedKey}=value&", builder.ToString());
        }

        [Theory]
        [InlineData(LongEnum.AboveInt32, "4294967296")]
        [InlineData(LongEnum.Negative, "-1")]
        public void GetEnumValue_NumericOptionWithLongBackedEnum_ReturnsUnderlyingValue(LongEnum input, string expected)
        {
            var result = EnumConverter.GetEnumValue(input, EnumOption.Numeric);

            Assert.Equal(expected, result);
        }

        [Fact]
        public void GetEnumValue_NumericOptionWithUnsignedEnum_ReturnsUnderlyingValue()
        {
            var result = EnumConverter.GetEnumValue(UnsignedEnum.Max, EnumOption.Numeric);

            Assert.Equal("4294967295", result);
        }

        [Fact]
        public void GetEnumValue_FlagCombination_ReturnsUnescapedNames()
        {
            var result = EnumConverter.GetEnumValue(TestEnum.Option1 | TestEnum.Option3, EnumOption.None);

            Assert.Equal("Option1, Option3", result);
        }

        public enum LongEnum : long
        {
            Negative = -1,
            AboveInt32 = 4294967296
        }

        public enum UnsignedEnum : uint
        {
            Max = uint.MaxValue
        }

        [Flags]
        public enum TestEnum
        {
            Option1 = 1,
            Option3 = 2
        }
    }
}
