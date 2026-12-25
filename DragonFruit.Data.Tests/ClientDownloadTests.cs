// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using DragonFruit.Data.Serializers;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class ClientDownloadTests
    {
        private const string DownloadUrl = "https://example.com/file.bin";

        [Theory]
        [InlineData(1)]
        [InlineData(100)]
        [InlineData(199)]
        public async Task PerformDownload_ContentLengthBelowProgressThreshold_WritesEntireBody(int contentLength)
        {
            var client = CreateClient(contentLength);
            using var destination = new MemoryStream();
            using var request = new HttpRequestMessage(HttpMethod.Get, DownloadUrl);

            var status = await client.PerformDownload(request, destination);

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(contentLength, destination.Length);
        }

        [Fact]
        public async Task PerformDownload_SmallBody_ReportsFinalProgress()
        {
            const int contentLength = 100;

            var client = CreateClient(contentLength);
            var progress = new RecordingProgress();
            using var destination = new MemoryStream();
            using var request = new HttpRequestMessage(HttpMethod.Get, DownloadUrl);

            (long BytesRead, long? TotalBytes) expected = (contentLength, contentLength);

            await client.PerformDownload(request, destination, progress);

            Assert.Equal(expected, progress.Reports[^1]);
        }

        private static ApiClient CreateClient(int contentLength)
        {
            var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[contentLength])
            });

            return new ApiClient<ApiJsonSerializer>
            {
                Handler = () => handler
            };
        }

        private sealed class RecordingProgress : IProgress<(long, long?)>
        {
            public List<(long, long?)> Reports { get; } = [];

            public void Report((long, long?) value) => Reports.Add(value);
        }
    }
}
