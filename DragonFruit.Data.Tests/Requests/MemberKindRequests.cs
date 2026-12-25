// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System.Net.Http;
using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests
{
    // values provided by methods instead of properties
    public partial class MethodParameterRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "from_method")]
        public string GetQueryValue() => "method_value";

        [RequestParameter(ParameterType.Header, "X-From-Method")]
        protected int GetHeaderValue() => 3;
    }

    // request with both a body and form parameters, where the body is expected to be used
    public partial class BodyAndFormRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";
        public override HttpMethod RequestMethod => HttpMethod.Post;

        [RequestParameter(ParameterType.Form, "form_value")]
        public string FormValue => "form";

        [RequestBody]
        public HttpContent Body { get; set; }
    }

    // request with a property that can be written to but not read
    public partial class WriteOnlyPropertyRequest : ApiRequest
    {
        private string _value;

        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "write_only")]
        public string WriteOnly
        {
            set => _value = value;
        }

        [RequestParameter(ParameterType.Query, "readable")]
        public string Readable => _value ?? "default";
    }

    // request with a list sent as headers using an option that would add brackets to the header name
    public partial class IndexedHeaderRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Header, "X-Tag")]
        [EnumerableOptions(EnumerableOption.Indexed)]
        public string[] Tags => ["first value", "second"];
    }
}
