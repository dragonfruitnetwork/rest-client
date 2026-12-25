// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Globalization;
using System.Linq;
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

        [Fact]
        public void BuildRequest_ClassInGlobalNamespace_BuildsRequest()
        {
            var request = new GlobalNamespaceRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("?scope=global", message.RequestUri!.Query);
        }

        [Fact]
        public void BuildRequest_ParameterNameWithQuoteAndBackslash_WritesNameUnchanged()
        {
            var request = new EscapedNameRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("https://example.com?na\"me\\=v", message.RequestUri!.OriginalString);
        }

        [Fact]
        public void BuildRequest_NullableReferenceValue_ReadsValueOnce()
        {
            var request = new CountedReadRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal(1, request.ReadCount);
        }

        [Fact]
        public void BuildRequest_StructHeaderValue_WritesTextForm()
        {
            var request = new ValueTypeHeaderRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("token", message.Headers.GetValues("X-Token").Single());
        }

        [Fact]
        public void BuildRequest_NullableValueTypeWithoutValue_OmitsHeader()
        {
            var request = new ValueTypeHeaderRequest { Optional = null };

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.False(message.Headers.Contains("X-Optional"));
        }

        [Fact]
        public void BuildRequest_NullableValueTypeWithValue_WritesUnderlyingValue()
        {
            var request = new ValueTypeHeaderRequest { Optional = 7 };

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal("7", message.Headers.GetValues("X-Optional").Single());
        }

        [Fact]
        public void BuildRequest_NonInvariantCulture_FormatsNumbersUsingInvariantCulture()
        {
            var request = new ValueTypeHeaderRequest();
            var originalCulture = CultureInfo.CurrentCulture;
            HttpRequestMessage message;

            try
            {
                // german uses a comma as the decimal separator
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                message = ((IRequestBuilder)request).BuildRequest(null);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            using (message)
            {
                Assert.Equal("1.5", message.Headers.GetValues("X-Ratio").Single());
            }
        }

        [Fact]
        public void CreateHttpRequestMessage_NonInvariantCulture_FormatsNumbersUsingInvariantCulture()
        {
            var request = new ValueTypeHeaderRequest();
            var originalCulture = CultureInfo.CurrentCulture;
            HttpRequestMessage message;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                message = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            using (message)
            {
                Assert.Equal("1.5", message.Headers.GetValues("X-Ratio").Single());
            }
        }

        [Fact]
        public void BuildRequest_IndexedListInHeader_SendsRepeatedHeader()
        {
            var request = new IndexedHeaderRequest();
            string[] expected = ["first value", "second"];

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Equal(expected, message.Headers.GetValues("X-Tag"));
        }

        [Fact]
        public void BuildRequest_PropertyDeclaredAsKeyValuePairEnumerable_WritesEachPair()
        {
            var request = new CollectionShapesRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.StartsWith("?a=1&b=2&", message.RequestUri!.Query);
        }

        [Fact]
        public void BuildRequest_ByteArrayInQuery_WritesEachByte()
        {
            var request = new CollectionShapesRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.Contains("bytes=1,2", message.RequestUri!.Query);
        }

        [Fact]
        public void BuildRequest_NullableStructCollectionWithValue_WritesEachItem()
        {
            var request = new CollectionShapesRequest();

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.EndsWith("ids=3,4", message.RequestUri!.Query);
        }

        [Fact]
        public void BuildRequest_NullableStructCollectionWithoutValue_OmitsParameter()
        {
            var request = new CollectionShapesRequest { Ids = null };

            using var message = ((IRequestBuilder)request).BuildRequest(null);

            Assert.DoesNotContain("ids=", message.RequestUri!.Query);
        }

        [Fact]
        public void BuildRequest_CollectionShapes_MatchesReflectionBuilder()
        {
            var request = new CollectionShapesRequest();

            using var sourceGenMessage = ((IRequestBuilder)request).BuildRequest(null);
            using var reflectionMessage = ReflectionRequestMessageBuilder.CreateHttpRequestMessage(request, null);

            Assert.Equal(reflectionMessage.RequestUri!.Query, sourceGenMessage.RequestUri!.Query);
        }

        private static string[] GetSortedQueryParameters(HttpRequestMessage message)
        {
            var parameters = message.RequestUri!.Query.TrimStart('?').Split('&');

            Array.Sort(parameters, StringComparer.Ordinal);
            return parameters;
        }
    }
}
