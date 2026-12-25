// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests
{
    // request using an attribute derived from <see cref="RequestParameterAttribute"/>
    public partial class DerivedAttributeRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [QueryParameter("derived")]
        public string Value => "value";
    }

    public class QueryParameterAttribute(string name) : RequestParameterAttribute(ParameterType.Query, name);

    // request with more than one body, where only the first is expected to be used
    public partial class MultipleBodyRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestBody]
        public System.Net.Http.HttpContent First => new System.Net.Http.StringContent("first");

        [RequestBody]
        public System.Net.Http.HttpContent Second => new System.Net.Http.StringContent("second");
    }
}
