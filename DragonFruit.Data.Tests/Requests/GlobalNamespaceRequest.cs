// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data;
using DragonFruit.Data.Requests;

// intentionally declared outside of a namespace
public partial class GlobalNamespaceRequest : ApiRequest
{
    public override string RequestPath => "https://example.com";

    [RequestParameter(ParameterType.Query, "scope")]
    public string Scope => "global";
}
