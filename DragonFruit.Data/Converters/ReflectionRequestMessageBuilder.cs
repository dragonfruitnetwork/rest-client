// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using DragonFruit.Data.Requests;
using DragonFruit.Data.Serializers;

namespace DragonFruit.Data.Converters
{
    public static class ReflectionRequestMessageBuilder
    {
        public static HttpRequestMessage CreateHttpRequestMessage(ApiRequest request, SerializerResolver serializers)
        {
            var requestType = request.GetType();
            var requestMembers = GetRequestMembers(requestType);
            var requestParams = requestMembers.Select(GetParameterInfo).Where(x => x != null).ToLookup(x => x.Value.ParameterType, x => (PropertyName: x.Value.ParameterName, x.Value.Accessor));

            var requestUri = new StringBuilder(request.RequestPath);

            // build query
            if (requestParams[ParameterType.Query].Any())
            {
                var queryBuilder = new StringBuilder();

                foreach (var queryParameter in requestParams[ParameterType.Query])
                {
                    WriteUriProperty(queryBuilder, queryParameter.PropertyName, queryParameter.Accessor, request);
                }

                if (queryBuilder.Length > 0)
                {
                    // trim trailing &
                    queryBuilder.Length--;
                    requestUri.Append('?').Append(queryBuilder);
                }
            }

            var requestMessage = new HttpRequestMessage(request.RequestMethod, requestUri.ToString());

            // add headers
            foreach (var headerParameter in requestParams[ParameterType.Header])
            {
                WriteHeaderProperty(requestMessage.Headers, headerParameter.PropertyName, headerParameter.Accessor, request);
            }

            // a body takes priority over form parameters (matching source-generated requests)
            var bodyMember = requestMembers.FirstOrDefault(x => x.Member.GetCustomAttribute<RequestBodyAttribute>() != null);

            if (bodyMember != null)
            {
                var bodyContent = bodyMember.GetValue(request);

                requestMessage.Content = bodyContent switch
                {
                    // a missing body is sent as no content, not passed to the serializer
                    null => null,

                    HttpContent httpContent => httpContent,
                    Stream stream => new StreamContent(stream),
                    byte[] byteArray => new ByteArrayContent(byteArray),

                    _ => serializers.Resolve(bodyMember.ValueType, DataDirection.Out).Serialize(bodyContent)
                };
            }
            else if (requestParams[ParameterType.Form].Any())
            {
                switch (requestType.GetCustomAttribute<FormBodyTypeAttribute>()?.BodyType ?? FormBodyType.UriEncoded)
                {
                    case FormBodyType.UriEncoded:
                    {
                        var formBuilder = new StringBuilder();

                        foreach (var formParameter in requestParams[ParameterType.Form])
                        {
                            WriteUriProperty(formBuilder, formParameter.PropertyName, formParameter.Accessor, request);
                        }

                        if (formBuilder.Length > 0)
                        {
                            // trim trailing &
                            formBuilder.Length--;
                        }

                        requestMessage.Content = new StringContent(formBuilder.ToString(), Encoding.UTF8, "application/x-www-form-urlencoded");
                        break;
                    }

                    case FormBodyType.Multipart:
                    {
                        var multipartForm = new MultipartFormDataContent();

                        foreach (var formParameter in requestParams[ParameterType.Form])
                        {
                            WriteMultipartProperty(multipartForm, formParameter.PropertyName, formParameter.Accessor, request);
                        }

                        requestMessage.Content = multipartForm;
                        break;
                    }

                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }

            return requestMessage;
        }

        private static void WriteUriProperty(StringBuilder destination, string parameterName, RequestMember accessor, object source)
        {
            var propertyValue = accessor.GetValue(source);

            if (propertyValue == null)
            {
                return;
            }

            if (IsEnumType(accessor.ValueType))
            {
                var options = accessor.Member.GetCustomAttribute<EnumOptionsAttribute>()?.Options ?? EnumOption.None;
                EnumConverter.WriteEnum(destination, (Enum)propertyValue, options, parameterName);

                return;
            }

            switch (propertyValue)
            {
                case string _:
                    goto default;

                // KeyValuePair<string, string>
                case IEnumerable<KeyValuePair<string, string>> dynamicPairs:
                    KeyValuePairConverter.WriteKeyValuePairs(destination, dynamicPairs);
                    break;

                // any enumerable
                case IEnumerable enumerable:
                {
                    var options = accessor.Member.GetCustomAttribute<EnumerableOptionsAttribute>();
                    EnumerableConverter.WriteEnumerable(destination, enumerable, options?.Options, parameterName, options?.Separator);
                    break;
                }

                // default handling
                default:
                    destination.Append(parameterName).Append('=').Append(Uri.EscapeDataString(FormatValue(propertyValue))).Append('&');
                    break;
            }
        }

        private static void WriteHeaderProperty(HttpHeaders collection, string parameterName, RequestMember accessor, object source)
        {
            var propertyValue = accessor.GetValue(source);

            if (propertyValue == null)
            {
                return;
            }

            if (IsEnumType(accessor.ValueType))
            {
                var options = accessor.Member.GetCustomAttribute<EnumOptionsAttribute>()?.Options ?? EnumOption.None;
                collection.Add(parameterName, EnumConverter.GetEnumValue((Enum)propertyValue, options));
                return;
            }

            switch (propertyValue)
            {
                case string _:
                    goto default;

                case IEnumerable<KeyValuePair<string, string>> dynamicPairs:
                {
                    foreach (var kvp in dynamicPairs)
                    {
                        collection.Add(kvp.Key, kvp.Value);
                    }

                    break;
                }

                case IEnumerable enumerable:
                {
                    var options = accessor.Member.GetCustomAttribute<EnumerableOptionsAttribute>();
                    var mode = options?.Options;

                    // header names can't contain brackets, so the modes that add them are sent as repeated headers instead
                    if (mode is EnumerableOption.Indexed or EnumerableOption.Unordered)
                    {
                        mode = EnumerableOption.Recursive;
                    }

                    foreach (var kvp in EnumerableConverter.GetPairs(enumerable, mode, parameterName, options?.Separator))
                    {
                        collection.Add(kvp.Key, kvp.Value);
                    }

                    break;
                }

                default:
                    collection.Add(parameterName, FormatValue(propertyValue));
                    break;
            }
        }

        private static void WriteMultipartProperty(MultipartFormDataContent multipartForm, string parameterName, RequestMember accessor, object source)
        {
            var value = accessor.GetValue(source);

            if (value == null)
            {
                return;
            }

            if (IsEnumType(accessor.ValueType))
            {
                var options = accessor.Member.GetCustomAttribute<EnumOptionsAttribute>()?.Options ?? EnumOption.None;
                multipartForm.Add(new StringContent(EnumConverter.GetEnumValue((Enum)value, options)), parameterName);
            }
            else
            {
                switch (value)
                {
                    case string _:
                        goto default;

                    case Stream stream:
                        multipartForm.Add(new StreamContent(stream), parameterName);
                        break;

                    case byte[] byteArray:
                        multipartForm.Add(new ByteArrayContent(byteArray), parameterName);
                        break;

                    case IEnumerable<KeyValuePair<string, string>> dynamicPairs:
                    {
                        foreach (var kvp in dynamicPairs)
                        {
                            if (kvp.Value != null)
                            {
                                multipartForm.Add(new StringContent(kvp.Value), kvp.Key);
                            }
                        }

                        break;
                    }

                    case IEnumerable enumerable:
                    {
                        var options = accessor.Member.GetCustomAttribute<EnumerableOptionsAttribute>();

                        foreach (var kvp in EnumerableConverter.GetPairs(enumerable, options?.Options, parameterName, options?.Separator))
                        {
                            multipartForm.Add(new StringContent(kvp.Value), kvp.Key);
                        }

                        break;
                    }

                    default:
                        multipartForm.Add(new StringContent(FormatValue(value)), parameterName);
                        break;
                }
            }
        }

        private static List<RequestMember> GetRequestMembers(Type requestType)
        {
            const BindingFlags memberFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

            var members = new List<RequestMember>();

            foreach (var property in requestType.GetProperties(memberFlags))
            {
                // properties that can't be read (and indexers, which need arguments) are unable to provide a value
                if (property.CanRead && property.GetIndexParameters().Length == 0)
                {
                    members.Add(new RequestMember(property, property.PropertyType));
                }
            }

            foreach (var method in requestType.GetMethods(memberFlags))
            {
                // only methods that can be called without any additional information are usable (special names exclude property accessors)
                if (!method.IsSpecialName && !method.IsGenericMethodDefinition && method.ReturnType != typeof(void) && method.GetParameters().Length == 0)
                {
                    members.Add(new RequestMember(method, method.ReturnType));
                }
            }

            return members;
        }

        private static (ParameterType ParameterType, string ParameterName, RequestMember Accessor)? GetParameterInfo(RequestMember member)
        {
            var attribute = member.Member.GetCustomAttribute<RequestParameterAttribute>();

            if (attribute != null)
            {
                return (attribute.ParameterType, attribute.Name ?? member.Member.Name, member);
            }

            return null;
        }

        private static string FormatValue(object value)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static bool IsEnumType(Type type)
        {
            return type.IsEnum || (Nullable.GetUnderlyingType(type)?.IsEnum ?? false);
        }

        /// <summary>
        /// A property or parameterless method that provides a value to a request
        /// </summary>
        private sealed class RequestMember(MemberInfo member, Type valueType)
        {
            public MemberInfo Member { get; } = member;
            public Type ValueType { get; } = valueType;

            public object? GetValue(object source) => Member switch
            {
                PropertyInfo property => property.GetValue(source),
                MethodInfo method => method.Invoke(source, null),

                _ => null
            };
        }
    }
}
