// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Requests;

// two requests sharing a class name, separated only by namespace
namespace DragonFruit.Data.Tests.Requests.V1
{
    public partial class VersionedRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com/v1";

        [RequestParameter(ParameterType.Query, "version")]
        public int Version => 1;
    }
}

namespace DragonFruit.Data.Tests.Requests.V2
{
    public partial class VersionedRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com/v2";

        [RequestParameter(ParameterType.Query, "version")]
        public int Version => 2;
    }
}

namespace DragonFruit.Data.Tests.Requests
{
    // a single request declared in more than one part
    public partial class SplitDeclarationRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com/split";

        [RequestParameter(ParameterType.Query, "first")]
        public string First => "1";
    }

    public partial class SplitDeclarationRequest
    {
        [RequestParameter(ParameterType.Query, "second")]
        public string Second => "2";
    }
}
