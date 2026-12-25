// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System.Collections.Generic;
using System.Net.Http;
using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests
{
    [FormBodyType(FormBodyType.Multipart)]
    public partial class MultipartTypesRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";
        public override HttpMethod RequestMethod => HttpMethod.Post;

        [RequestParameter(ParameterType.Form, "mode")]
        [EnumOptions(EnumOption.StringLower)]
        public MultipartTestEnum Mode => MultipartTestEnum.Second;

        [RequestParameter(ParameterType.Form, "optional_mode")]
        public MultipartTestEnum? OptionalMode { get; set; }

        [RequestParameter(ParameterType.Form, "count")]
        public int Count => 5;

        [RequestParameter(ParameterType.Form, "limit")]
        public int? Limit { get; set; }

        [RequestParameter(ParameterType.Form, "enabled")]
        public bool Enabled => true;

        [RequestParameter(ParameterType.Form, "tags")]
        [EnumerableOptions(EnumerableOption.Indexed)]
        public IEnumerable<string> Tags => ["a", "b"];
    }

    public enum MultipartTestEnum
    {
        First = 1,
        Second = 2
    }
}
