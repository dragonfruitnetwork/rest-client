// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DragonFruit.Data.Tests
{
    internal sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        /// <summary>
        /// The <see cref="HttpVersionPolicy"/> of the last request received
        /// </summary>
        public HttpVersionPolicy? LastRequestVersionPolicy { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestVersionPolicy = request.VersionPolicy;

            return Task.FromResult(responder(request));
        }
    }
}
