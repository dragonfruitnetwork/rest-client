using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Roslyn.Tests.TestData;

/// <summary>
/// Dummy file-local request, which can't be extended by the source generator (DA0008)
/// </summary>
file class DA0008 : ApiRequest
{
    [RequestParameter]
    public string TestParam { get; set; }
}
