// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests
{
    // request with values only the request class itself is able to read
    public partial class PrivateMemberRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "private_property")]
        private string PrivateProperty => "1";

        [RequestParameter(ParameterType.Query, "private_getter")]
        public string PrivateGetter { private get; set; } = "2";

        [RequestParameter(ParameterType.Query, "internal_property")]
        internal string InternalProperty => "3";

        [RequestParameter(ParameterType.Query, "private_method")]
        private string GetPrivateValue() => "4";
    }

    // request with a value that can't be read by classes deriving from it
    public partial class PrivateMemberBaseRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "base_private")]
        private string BasePrivate => "hidden";

        [RequestParameter(ParameterType.Query, "base_protected")]
        protected string BaseProtected => "visible";
    }

    public partial class PrivateMemberDerivedRequest : PrivateMemberBaseRequest;
}
