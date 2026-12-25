// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using DragonFruit.Data.Converters;
using DragonFruit.Data.Requests;
using DragonFruit.Data.Serializers;
using DragonFruit.Data.Tests.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class RequestBodyTests
    {
        private readonly SerializerResolver _serializers = new(new ApiJsonSerializer());

        [Fact]
        public async Task BuildRequest_StructBody_SerializesValue()
        {
            var request = new TypedBodyRequest<BodyPoint>(new BodyPoint { X = 1 });

            using var message = ((IRequestBuilder)request).BuildRequest(_serializers);

            Assert.Equal("{\"X\":1}", await message.Content!.ReadAsStringAsync());
        }

        [Fact]
        public async Task BuildRequest_StructBody_MatchesReflectionBuilder()
        {
            var request = new TypedBodyRequest<BodyPoint>(new BodyPoint { X = 1 });

            using var sourceGenMessage = ((IRequestBuilder)request).BuildRequest(_serializers);
            using var reflectionMessage = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, _serializers);

            Assert.Equal(await reflectionMessage.Content!.ReadAsStringAsync(), await sourceGenMessage.Content!.ReadAsStringAsync());
        }

        [Fact]
        public void BuildRequest_NullableStructBodyWithoutValue_SendsNoContent()
        {
            var request = new TypedBodyRequest<BodyPoint?>(null);

            using var message = ((IRequestBuilder)request).BuildRequest(_serializers);

            Assert.Null(message.Content);
        }

        [Fact]
        public void BuildRequest_HttpContentHeldByObjectBody_SendsContentAsIs()
        {
            using var content = new StringContent("raw");
            var request = new TypedBodyRequest<object>(content);

            using var message = ((IRequestBuilder)request).BuildRequest(_serializers);

            Assert.Same(content, message.Content);
        }

        [Fact]
        public async Task BuildRequest_StreamBody_SendsStreamContents()
        {
            var request = new StreamBodyRequest { Body = new MemoryStream(Encoding.UTF8.GetBytes("stream")) };

            using var message = ((IRequestBuilder)request).BuildRequest(_serializers);

            Assert.Equal("stream", await message.Content!.ReadAsStringAsync());
        }

        [Fact]
        public void BuildRequest_NullStreamBody_SendsNoContent()
        {
            var request = new StreamBodyRequest { Body = null };

            using var message = ((IRequestBuilder)request).BuildRequest(_serializers);

            Assert.Null(message.Content);
        }

        [Fact]
        public async Task BuildRequest_ByteArrayBody_SendsBytes()
        {
            var request = new ByteArrayBodyRequest { Body = Encoding.UTF8.GetBytes("bytes") };

            using var message = ((IRequestBuilder)request).BuildRequest(_serializers);

            Assert.Equal("bytes", await message.Content!.ReadAsStringAsync());
        }

        [Fact]
        public async Task BuildRequest_ByteArrayBody_MatchesReflectionBuilder()
        {
            var request = new ByteArrayBodyRequest { Body = Encoding.UTF8.GetBytes("bytes") };

            using var sourceGenMessage = ((IRequestBuilder)request).BuildRequest(_serializers);
            using var reflectionMessage = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, _serializers);

            Assert.Equal(await reflectionMessage.Content!.ReadAsStringAsync(), await sourceGenMessage.Content!.ReadAsStringAsync());
        }
    }
}
