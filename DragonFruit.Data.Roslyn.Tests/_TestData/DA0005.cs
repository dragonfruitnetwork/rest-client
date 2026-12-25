using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Roslyn.Tests.TestData;

// base request with a private getter/private method (unreadable by inheritors)
public abstract class DA0005 : ApiRequest
{
    [RequestParameter]
    public string Parameter { private get; set; }
    
    [RequestParameter]
    private bool IsParameterSet() => Parameter != null;
}