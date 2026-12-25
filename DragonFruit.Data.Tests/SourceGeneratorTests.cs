// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Net.Http;
using System.Threading.Tasks;
using DragonFruit.Data.Converters;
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

        [Fact]
        public void DerivedAttributeRequest_SourceGeneration_IsSkipped()
        {
            ApiRequest request = new DerivedAttributeRequest();

            Assert.IsNotAssignableFrom<IRequestBuilder>(request);
        }

        [Fact]
        public void CreateHttpRequestMessage_DerivedAttribute_IncludesParameter()
        {
            var request = new DerivedAttributeRequest();

            using var message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal("?derived=value", message.RequestUri!.Query);
        }

        [Fact]
        public async Task BuildRequest_MultipleBodies_UsesFirstBody()
        {
            var request = new MultipleBodyRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("first", await message.Content!.ReadAsStringAsync());
        }

        [Fact]
        public void BuildRequest_KeywordStaticAndInheritedGenericMembers_IncludesEachValue()
        {
            var request = new AccessorShapesRequest();
            string[] expected = ["keyword=k", "static_base=Int32", "static_method=s"];

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal(expected, GetSortedQueryParameters(message));
        }

        [Fact]
        public void BuildRequest_KeywordStaticAndInheritedGenericMembers_MatchesReflectionBuilder()
        {
            var request = new AccessorShapesRequest();

            using var sourceGenMessage = ((IRequestBuilder)request).BuildRequest(null);
            using var reflectionMessage = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal(GetSortedQueryParameters(reflectionMessage), GetSortedQueryParameters(sourceGenMessage));
        }

        [Fact]
        public void BuildRequest_PrivateAndInternalMembers_IncludesEachValue()
        {
            var request = new PrivateMemberRequest();
            string[] expected = ["internal_property=3", "private_getter=2", "private_method=4", "private_property=1"];

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal(expected, GetSortedQueryParameters(message));
        }

        [Fact]
        public void BuildRequest_PrivateAndInternalMembers_MatchesReflectionBuilder()
        {
            var request = new PrivateMemberRequest();

            using var sourceGenMessage = ((IRequestBuilder)request).BuildRequest(null);
            using var reflectionMessage = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal(GetSortedQueryParameters(reflectionMessage), GetSortedQueryParameters(sourceGenMessage));
        }

        [Fact]
        public void BuildRequest_PrivateMemberDeclaredByBaseClass_ExcludesValue()
        {
            var request = new PrivateMemberDerivedRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("?base_protected=visible", message.RequestUri!.Query);
        }

        [Fact]
        public void BuildRequest_PrivateMemberDeclaredByOwnClass_IncludesValue()
        {
            var request = new PrivateMemberBaseRequest();
            string[] expected = ["base_private=hidden", "base_protected=visible"];

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal(expected, GetSortedQueryParameters(message));
        }

        private static string[] GetSortedQueryParameters(HttpRequestMessage message)
        {
            var parameters = message.RequestUri!.Query.TrimStart('?').Split('&');

            Array.Sort(parameters, StringComparer.Ordinal);
            return parameters;
        }
    }
}
