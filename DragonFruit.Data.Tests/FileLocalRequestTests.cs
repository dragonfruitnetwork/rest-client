// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using DragonFruit.Data.Converters;
using DragonFruit.Data.Requests;
using Xunit;

namespace DragonFruit.Data.Tests
{
    public class FileLocalRequestTests
    {
        [Fact]
        public void FileLocalRequest_SourceGeneration_IsSkipped()
        {
            ApiRequest request = new FileLocalRequest();

            Assert.IsNotAssignableFrom<IRequestBuilder>(request);
        }

        [Fact]
        public void CreateHttpRequestMessage_FileLocalRequest_IncludesParameters()
        {
            var request = new FileLocalRequest();

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal("?scope=file", message.RequestUri!.Query);
        }
    }

    file class FileLocalRequest : ApiRequest
    {
        public override string RequestPath => "https://example.com";

        [RequestParameter(ParameterType.Query, "scope")]
        public string Scope => "file";
    }
}
