using DragonFruit.Data.Requests;

namespace DragonFruit.Data.Roslyn.Tests.TestData;

// request with a private member (readable by itself)
public partial class DA0005_Base : ApiRequest
{
    [RequestParameter]
    private string Secret => "value";
}

// request inheriting a private member (unreadable)
public partial class DA0005_Derived : DA0005_Base;
