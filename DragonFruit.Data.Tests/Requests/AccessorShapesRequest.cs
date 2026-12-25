// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Tests.Requests.Shared
{
    public abstract class GenericBaseRequest<T> : ApiRequest
    {
        [RequestParameter(ParameterType.Query, "static_base")]
        public static string BaseStatic => typeof(T).Name;
    }
}

namespace DragonFruit.Data.Tests.Requests
{
    // request with members have accessors that are too complicated for the source generator to handle 
    public partial class AccessorShapesRequest : Shared.GenericBaseRequest<int>
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "keyword")]
        public string @class => "k";

        [RequestParameter(ParameterType.Query, "static_method")]
        public static string GetStaticValue() => "s";

        [RequestParameter(ParameterType.Query, "indexer")]
        public string this[int index] => "i";

        [RequestParameter(ParameterType.Query, "generic_method")]
        public string GetGenericValue<TValue>() => "g";
    }
}
