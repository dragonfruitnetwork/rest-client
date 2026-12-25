// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests
{
    // request with a parameter name containing characters that need escaping when written as a string in code
    public partial class EscapedNameRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "na\"me\\")]
        public string Value => "v";
    }

    // request that counts how many times its value is read
    public partial class CountedReadRequest : ApiRequest
    {
        public int ReadCount { get; private set; }

        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Header, "X-Counted")]
        public string Counted
        {
            get
            {
                ReadCount++;
                return "value";
            }
        }
    }

    // request with values that can never be null, including a struct that can't be compared to null
    public partial class ValueTypeHeaderRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Header, "X-Token")]
        public HeaderToken Token => new();

        [RequestParameter(ParameterType.Header, "X-Ratio")]
        public double Ratio => 1.5;

        [RequestParameter(ParameterType.Header, "X-Optional")]
        public int? Optional { get; set; }
    }

    public readonly struct HeaderToken
    {
        public override string ToString() => "token";
    }
}
