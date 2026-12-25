// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Requests;
using DragonFruit.Data.Tests.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class SourceGeneratorTests
    {
        [Fact]
        public void BuildRequest_ClassNameSharedAcrossNamespaces_BuildsFirstRequest()
        {
            var request = new Requests.V1.VersionedRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("https://example.com/v1?version=1", message.RequestUri!.AbsoluteUri);
        }

        [Fact]
        public void BuildRequest_ClassNameSharedAcrossNamespaces_BuildsSecondRequest()
        {
            var request = new Requests.V2.VersionedRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("https://example.com/v2?version=2", message.RequestUri!.AbsoluteUri);
        }

        [Fact]
        public void BuildRequest_ClassSplitOverPartialDeclarations_IncludesParametersFromEveryPart()
        {
            var request = new SplitDeclarationRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("?first=1&second=2", message.RequestUri!.Query);
        }
    }
}
