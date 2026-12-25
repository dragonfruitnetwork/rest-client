// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DragonFruit.Data.Converters;
using DragonFruit.Data.Tests.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class ReflectionRequestBuilderTests
    {
        [Fact]
        public void CreateHttpRequestMessage_ParameterFromMethod_AddsToQuery()
        {
            var request = new MethodParameterRequest();

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal("?from_method=method_value", message.RequestUri!.Query);
        }

        [Fact]
        public void CreateHttpRequestMessage_ParameterFromNonPublicMethod_AddsToHeaders()
        {
            var request = new MethodParameterRequest();

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal("3", message.Headers.GetValues("X-From-Method").Single());
        }

        [Fact]
        public async Task CreateHttpRequestMessage_BodyAndFormParameters_UsesBody()
        {
            var request = new BodyAndFormRequest { Body = new StringContent("body") };

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal("body", await message.Content!.ReadAsStringAsync());
        }

        [Fact]
        public void CreateHttpRequestMessage_NullBody_SendsNoContent()
        {
            var request = new BodyAndFormRequest { Body = null };

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Null(message.Content);
        }

        [Fact]
        public void CreateHttpRequestMessage_WriteOnlyProperty_IsIgnored()
        {
            var request = new WriteOnlyPropertyRequest { WriteOnly = "value" };

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal("?readable=value", message.RequestUri!.Query);
        }

        [Fact]
        public void CreateHttpRequestMessage_IndexedListInHeader_SendsRepeatedHeader()
        {
            var request = new IndexedHeaderRequest();
            string[] expected = ["first value", "second"];

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal(expected, message.Headers.GetValues("X-Tag"));
        }
    }
}
