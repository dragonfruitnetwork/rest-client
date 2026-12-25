// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Net.Http;
using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests
{
    // request with collections declared in ways that need care to recognise
    public partial class CollectionShapesRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        // declared as the interface itself, not a type implementing it
        [RequestParameter(ParameterType.Query, "pairs")]
        public IEnumerable<KeyValuePair<string, string>> Pairs => [new("a", "1"), new("b", "2")];

        [RequestParameter(ParameterType.Query, "bytes")]
        public byte[] Bytes => [1, 2];

        [RequestParameter(ParameterType.Query, "ids")]
        public ImmutableArray<int>? Ids { get; set; } = ImmutableArray.Create(3, 4);
    }

    public struct BodyPoint
    {
        public int X { get; set; }
    }

    // request with a body of a type decided by the caller
    public partial class TypedBodyRequest<T>(T body) : ApiRequest
    {
        public override string RequestPath => "https://example.com";
        public override HttpMethod RequestMethod => HttpMethod.Post;

        [RequestBody]
        public T Body { get; } = body;
    }

    public partial class StreamBodyRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";
        public override HttpMethod RequestMethod => HttpMethod.Post;

        [RequestBody]
        public MemoryStream Body { get; set; }
    }

    public partial class ByteArrayBodyRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";
        public override HttpMethod RequestMethod => HttpMethod.Post;

        [RequestBody]
        public byte[] Body { get; set; }
    }
}
