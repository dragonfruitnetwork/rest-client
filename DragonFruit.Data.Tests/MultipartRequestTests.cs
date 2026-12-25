// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using DragonFruit.Data.Converters;
using DragonFruit.Data.Requests;
using DragonFruit.Data.Tests.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class MultipartRequestTests
    {
        [Fact]
        public async Task BuildRequest_MultipartFormWithNonStringValues_WritesEachValueAsText()
        {
            var request = new MultipartTypesRequest();
            string[] expected = ["count=5", "enabled=True", "mode=second", "tags[0]=a", "tags[1]=b"];

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal(expected, await ReadFormPartsAsync(message));
        }

        [Fact]
        public async Task BuildRequest_MultipartFormWithNullableValuesSet_WritesUnderlyingValues()
        {
            var request = new MultipartTypesRequest
            {
                Limit = 10,
                OptionalMode = MultipartTestEnum.First
            };

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            var parts = await ReadFormPartsAsync(message);
            Assert.Contains("limit=10", parts);
            Assert.Contains("optional_mode=First", parts);
        }

        [Fact]
        public async Task BuildRequest_MultipartFormWithNonStringValues_MatchesReflectionBuilder()
        {
            var request = new MultipartTypesRequest
            {
                Limit = 10,
                OptionalMode = MultipartTestEnum.First
            };

            using var sourceGenMessage = ((IRequestBuilder)request).BuildRequest(null);
            using var reflectionMessage = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal(await ReadFormPartsAsync(reflectionMessage), await ReadFormPartsAsync(sourceGenMessage));
        }

        private static async Task<string[]> ReadFormPartsAsync(HttpRequestMessage message)
        {
            var form = Assert.IsType<MultipartFormDataContent>(message.Content);
            var parts = new List<string>();

            foreach (var part in form)
            {
                var name = part.Headers.ContentDisposition?.Name?.Trim('"');
                parts.Add($"{name}={await part.ReadAsStringAsync()}");
            }

            parts.Sort(StringComparer.Ordinal);
            return parts.ToArray();
        }
    }
}
