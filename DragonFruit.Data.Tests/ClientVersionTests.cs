// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using DragonFruit.Data.Serializers;
using DragonFruit.Data.Tests.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class ClientVersionTests
    {
        private const string RequestUrl = "https://example.com/";

        private readonly StubHttpMessageHandler _handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK));

        [Fact]
        public async Task PerformAsync_ApiRequest_AllowsHttpVersionUpgrade()
        {
            var client = CreateClient();

            using var response = await client.PerformAsync(new BasicEchoRequest());

            Assert.Equal(HttpVersionPolicy.RequestVersionOrHigher, _handler.LastRequestVersionPolicy);
        }

        [Fact]
        public async Task PerformAsync_Url_AllowsHttpVersionUpgrade()
        {
            var client = CreateClient();

            using var response = await client.PerformAsync(RequestUrl);

            Assert.Equal(HttpVersionPolicy.RequestVersionOrHigher, _handler.LastRequestVersionPolicy);
        }

        [Fact]
        public async Task PerformAsync_HttpRequestMessageWithExplicitVersionPolicy_KeepsPolicy()
        {
            var client = CreateClient();
            var request = new HttpRequestMessage(HttpMethod.Get, RequestUrl)
            {
                VersionPolicy = HttpVersionPolicy.RequestVersionExact
            };

            using var response = await client.PerformAsync(request);

            Assert.Equal(HttpVersionPolicy.RequestVersionExact, _handler.LastRequestVersionPolicy);
        }

        private ApiClient CreateClient() => new ApiClient<ApiJsonSerializer>
        {
            Handler = () => _handler
        };
    }
}
