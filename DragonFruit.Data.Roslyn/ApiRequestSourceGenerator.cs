// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using DragonFruit.Data.Converters;
using DragonFruit.Data.Requests;
using DragonFruit.Data.Roslyn.Entities;
using DragonFruit.Data.Roslyn.Enums;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DragonFruit.Data.Roslyn
{
    [Generator(LanguageNames.CSharp)]
    public class ApiRequestSourceGenerator : IIncrementalGenerator
    {
        private static readonly HashSet<SpecialType> SupportedCollectionTypes =
        [
            ..new[]
            {
                SpecialType.System_Array,
                SpecialType.System_Collections_IEnumerable,
                SpecialType.System_Collections_Generic_IList_T,
                SpecialType.System_Collections_Generic_ICollection_T,
                SpecialType.System_Collections_Generic_IEnumerable_T,
                SpecialType.System_Collections_Generic_IReadOnlyList_T,
                SpecialType.System_Collections_Generic_IReadOnlyCollection_T
            }
        ];

        public static readonly DiagnosticDescriptor GenerationFailedRule = new("DA0009", "Request builder generation failed", "A request builder could not be generated for '{0}', so its requests will be built using reflection instead: {1}", "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var apiRequestDerivedClasses = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: (syntaxNode, _) => syntaxNode is ClassDeclarationSyntax classDecl && classDecl.Modifiers.Any(x => x.IsKind(SyntaxKind.PartialKeyword)),
                transform: (generatorSyntaxContext, _) => GetSemanticTarget(generatorSyntaxContext));

            var targets = context.CompilationProvider.Combine(apiRequestDerivedClasses.Where(x => x != null).Collect());
            context.RegisterSourceOutput(targets, (spc, source) => Execute(source.Item1, source.Item2, spc));
        }

        private void Execute(Compilation compilation, ImmutableArray<ClassDeclarationSyntax> requestClasses, SourceProductionContext context)
        {
            if (requestClasses.IsDefaultOrEmpty)
            {
                return;
            }

            var httpContentSymbol = compilation.GetTypeByMetadataName(typeof(HttpContent).FullName);
            var apiRequestSymbol = compilation.GetTypeByMetadataName(typeof(ApiRequest).FullName);

            // nothing can be generated if the runtime library isn't referenced (or can't be resolved to a single type)
            if (apiRequestSymbol == null)
            {
                return;
            }

            // each partial declaration is returned (dedupe on type symbol)...
            var processedClasses = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

            // and same-name classes in different namespaces can conflict (create hint name and discriminate on that)
            var usedHintNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var classDeclaration in requestClasses.Distinct())
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var model = compilation.GetSemanticModel(classDeclaration.SyntaxTree, true);
                    var classSymbol = model.GetDeclaredSymbol(classDeclaration);

                    if (classSymbol == null || !processedClasses.Add(classSymbol))
                    {
                        continue;
                    }

                    var metadata = GetRequestSymbolMetadata(compilation, classSymbol);

                    // the request uses something that can't be represented in generated code
                    if (metadata == null)
                    {
                        continue;
                    }

                    // check if body is derived from httpcontent
                    var requestBodyType = RequestBodyType.None;

                    if (metadata.BodyProperty != null)
                    {
                        var isHttpContent = SymbolEqualityComparer.Default.Equals(metadata.BodyProperty.ReturnType, httpContentSymbol) || DerivesFrom(metadata.BodyProperty.ReturnType, httpContentSymbol);
                        requestBodyType = isHttpContent ? RequestBodyType.CustomBodyDirect : RequestBodyType.CustomBodySerialized;
                    }
                    else if (metadata.Properties[ParameterType.Form].Any())
                    {
                        requestBodyType = metadata.FormBodyType == FormBodyType.Multipart ? RequestBodyType.FormMultipart : RequestBodyType.FormUriEncoded;
                    }

                    var requireNewKeyword = WillHideOtherMembers(classSymbol, apiRequestSymbol);
                    var source = ApiRequestSourceBuilder.Build(classSymbol, metadata, requestBodyType, requireNewKeyword);

                    context.AddSource(GetUniqueHintName(classSymbol, usedHintNames), source);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    context.ReportDiagnostic(Diagnostic.Create(GenerationFailedRule, classDeclaration.Identifier.GetLocation(), classDeclaration.Identifier.Text, e.Message));
                }
            }
        }

        /// <summary>
        /// Creates a hint name from the namespace and metadata name of the class (which includes generic arity),
        /// so classes sharing a name across namespaces or with differing type parameters don't collide.
        /// </summary>
        private static string GetUniqueHintName(INamedTypeSymbol classSymbol, HashSet<string> usedHintNames)
        {
            var qualifiedName = classSymbol.ContainingNamespace.IsGlobalNamespace
                ? classSymbol.MetadataName
                : $"{classSymbol.ContainingNamespace.ToDisplayString()}.{classSymbol.MetadataName}";

            // only a limited set of characters are permitted in hint names
            var nameBuilder = new StringBuilder(qualifiedName.Length);

            foreach (var character in qualifiedName)
            {
                nameBuilder.Append(char.IsLetterOrDigit(character) || character is '.' or '_' or '-' ? character : '_');
            }

            var baseName = nameBuilder.ToString();
            var hintName = $"{baseName}.dragonfruit.g.cs";

            // sanitising and case-insensitivity can still produce duplicates (i.e. Request and request)
            for (var suffix = 2; !usedHintNames.Add(hintName); suffix++)
            {
                hintName = $"{baseName}_{suffix}.dragonfruit.g.cs";
            }

            return hintName;
        }

        private static ClassDeclarationSyntax GetSemanticTarget(GeneratorSyntaxContext context)
        {
            var model = context.SemanticModel;
            var classDeclaration = (ClassDeclarationSyntax)context.Node;

            var apiRequestSymbol = context.SemanticModel.Compilation.GetTypeByMetadataName(typeof(ApiRequest).FullName);
            var classSymbol = ModelExtensions.GetDeclaredSymbol(model, classDeclaration) as INamedTypeSymbol;

            // ensure the class isn't abstract
            if (classSymbol?.IsAbstract != false)
            {
                return null;
            }

            // file-local types can't be extended from another file
            if (classSymbol.IsFileLocal)
            {
                return null;
            }

            // don't allow processing nested classes
            if (classSymbol.ContainingType != null)
            {
                return null;
            }

            // check if class is derived from ApiRequest
            while (classSymbol != null)
            {
                if (classSymbol.Equals(apiRequestSymbol, SymbolEqualityComparer.Default))
                {
                    return classDeclaration;
                }

                classSymbol = classSymbol.BaseType;
            }

            return null;
        }

        /// <summary>
        /// Collects information from classes regarding properties and methods decorated with <see cref="RequestParameterAttribute"/> and <see cref="RequestBodyAttribute"/> to use in source generation.
        /// Applies inheritance rules to ensure that candidates are not duplicated.
        /// </summary>
        /// <returns>The metadata for the request, or <c>null</c> if the request can't be represented in generated code</returns>
        private static RequestSymbolMetadata GetRequestSymbolMetadata(Compilation compilation, INamedTypeSymbol symbol)
        {
            var metadata = new RequestSymbolMetadata
            {
                Properties = Enum.GetValues(typeof(ParameterType)).Cast<ParameterType>().ToDictionary(x => x, _ => new List<SymbolMetadata>())
            };

            // get types used in member processing
            var enumerableParameterAttribute = compilation.GetTypeByMetadataName(typeof(EnumerableOptionsAttribute).FullName);
            var requestParameterAttribute = compilation.GetTypeByMetadataName(typeof(RequestParameterAttribute).FullName);
            var enumParameterAttribute = compilation.GetTypeByMetadataName(typeof(EnumOptionsAttribute).FullName);
            var requestBodyAttribute = compilation.GetTypeByMetadataName(typeof(RequestBodyAttribute).FullName);
            var formBodyTypeAttribute = compilation.GetTypeByMetadataName(typeof(FormBodyTypeAttribute).FullName);

            var enumerableTypeSymbol = compilation.GetTypeByMetadataName(typeof(IEnumerable).FullName);
            var apiRequestBaseType = compilation.GetTypeByMetadataName(typeof(ApiRequest).FullName);
            var streamTypeSymbol = compilation.GetTypeByMetadataName(typeof(Stream).FullName);

            // create IEnumerable<KeyValuePair<string, string>> impl
            var stringTypeSymbol = compilation.GetSpecialType(SpecialType.System_String);
            var keyValuePairTypeSymbol = compilation.GetTypeByMetadataName(typeof(KeyValuePair<,>).FullName);
            var genericEnumerableTypeSymbol = compilation.GetTypeByMetadataName(typeof(IEnumerable<>).FullName);

            // types can fail to resolve if they're missing or defined in more than one referenced assembly
            if (requestParameterAttribute == null || requestBodyAttribute == null || apiRequestBaseType == null || enumerableTypeSymbol == null || keyValuePairTypeSymbol == null || genericEnumerableTypeSymbol == null)
            {
                return null;
            }

            var constructedKeyValuePairTypeSymbol = keyValuePairTypeSymbol.Construct(stringTypeSymbol, stringTypeSymbol);
            var keyValuePairEnumerableTypeSymbol = genericEnumerableTypeSymbol.Construct(constructedKeyValuePairTypeSymbol);

            // attributes deriving from the built-in ones are only understood at runtime, so requests using them are left to the reflection-based builder
            var knownAttributes = new[] { requestParameterAttribute, requestBodyAttribute, formBodyTypeAttribute, enumParameterAttribute, enumerableParameterAttribute };

            // track properties already visited
            var depth = 0;
            var currentSymbol = symbol;
            var consumedProperties = new HashSet<string>();

            do
            {
                // check for body type attribute
                if (currentSymbol.GetAttributes().Any(x => IsDerivedAttribute(x, knownAttributes)))
                {
                    return null;
                }

                var formBodyInfo = currentSymbol.GetAttributes().FirstOrDefault(x => x.AttributeClass?.Equals(formBodyTypeAttribute, SymbolEqualityComparer.Default) == true);

                // attribute arguments are read defensively, as they can be missing or invalid while code is being written
                if (formBodyInfo?.ConstructorArguments.FirstOrDefault().Value is int formBodyTypeValue)
                {
                    metadata.FormBodyType ??= (FormBodyType)formBodyTypeValue;
                }

                // locate and add symbol metadata
                foreach (var candidate in currentSymbol.GetMembers().Where(IsSupportedMember))
                {
                    if (candidate.GetAttributes().Any(x => IsDerivedAttribute(x, knownAttributes)))
                    {
                        return null;
                    }

                    var parameterAttribute = candidate.GetAttributes().FirstOrDefault(x => x.AttributeClass?.Equals(requestParameterAttribute, SymbolEqualityComparer.Default) == true);
                    var bodyAttribute = candidate.GetAttributes().FirstOrDefault(x => x.AttributeClass?.Equals(requestBodyAttribute, SymbolEqualityComparer.Default) == true);

                    // ensure properties overwritten using "new" are not processed twice
                    if ((parameterAttribute == null && bodyAttribute == null) || !consumedProperties.Add(candidate.MetadataName))
                    {
                        continue;
                    }

                    var returnType = candidate switch
                    {
                        IPropertySymbol propertySymbol => propertySymbol.Type,
                        IMethodSymbol methodSymbol => methodSymbol.ReturnType,

                        _ => throw new NotSupportedException()
                    };

                    // if a method is declared, ensure it's not void
                    if (returnType.SpecialType == SpecialType.System_Void)
                    {
                        continue;
                    }

                    // check if property and has a getter
                    var candidateMethod = candidate switch
                    {
                        IPropertySymbol propertySymbol => FindGetter(propertySymbol),
                        IMethodSymbol methodSymbol => methodSymbol,

                        _ => throw new NotSupportedException()
                    };

                    // the generated code is part of the request class, so it can use anything the class itself is able to (including its own private members)
                    if (candidateMethod == null || !IsAccessibleFrom(compilation, symbol, candidate, candidateMethod))
                    {
                        continue;
                    }

                    // check if value is decorated with RequestBodyAttribute (only the first body found is used)
                    if (bodyAttribute != null)
                    {
                        metadata.BodyProperty ??= new SymbolMetadata(candidate, returnType);
                        continue;
                    }

                    SymbolMetadata symbolMetadata;

                    // skip parameters with a missing or unknown location
                    var parameterArguments = parameterAttribute.ConstructorArguments;

                    if (parameterArguments.Length == 0 || parameterArguments[0].Value is not int parameterTypeValue || !metadata.Properties.TryGetValue((ParameterType)parameterTypeValue, out var parameterList))
                    {
                        continue;
                    }

                    var parameterName = (parameterArguments.Length > 1 ? parameterArguments[1].Value as string : null) ?? candidate.Name;

                    // handle enums (including nullable enums)
                    var underlyingEnumType = GetUnderlyingEnumType(returnType);
                    if (underlyingEnumType != null)
                    {
                        var enumOptions = candidate.GetAttributes().FirstOrDefault(x => x.AttributeClass?.Equals(enumParameterAttribute, SymbolEqualityComparer.Default) == true);

                        symbolMetadata = new EnumSymbolMetadata(candidate, returnType, parameterName)
                        {
                            EnumOption = enumOptions?.ConstructorArguments.FirstOrDefault().Value is int enumOptionValue ? (EnumOption)enumOptionValue : EnumOption.None
                        };
                    }
                    // string (IEnumerable<char>)
                    else if (returnType.SpecialType == SpecialType.System_String)
                    {
                        symbolMetadata = new ParameterSymbolMetadata(candidate, returnType, parameterName);
                    }
                    // Stream
                    else if (SymbolEqualityComparer.Default.Equals(returnType, streamTypeSymbol) || DerivesFrom(returnType, streamTypeSymbol))
                    {
                        symbolMetadata = new ParameterSymbolMetadata(candidate, returnType, parameterName, RequestSymbolType.Stream);
                    }
                    else
                    {
                        // other enumerable types (and default)
                        switch (SupportedCollectionTypes.Contains(returnType.SpecialType) || returnType.AllInterfaces.Any(x => x.Equals(enumerableTypeSymbol, SymbolEqualityComparer.Default)))
                        {
                            // byte[]
                            case true when returnType is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte }:
                                symbolMetadata = new ParameterSymbolMetadata(candidate, returnType, parameterName, RequestSymbolType.ByteArray);
                                break;

                            // IEnumerable<KeyValuePair<string, string>>
                            case true when returnType.AllInterfaces.Any(x => x.Equals(keyValuePairEnumerableTypeSymbol, SymbolEqualityComparer.Default)):
                                symbolMetadata = new KeyValuePairSymbolMetadata(candidate, returnType, parameterName);
                                break;

                            // IEnumerable
                            case true:
                            {
                                var enumerableOptions = candidate.GetAttributes().FirstOrDefault(x => x.AttributeClass?.Equals(enumerableParameterAttribute, SymbolEqualityComparer.Default) == true);
                                var enumerableArguments = enumerableOptions?.ConstructorArguments ?? ImmutableArray<TypedConstant>.Empty;

                                symbolMetadata = new EnumerableSymbolMetadata(candidate, returnType, parameterName)
                                {
                                    Separator = (enumerableArguments.Length > 1 ? enumerableArguments[1].Value as string : null) ?? EnumerableConverter.DefaultSeparator,
                                    EnumerableOption = enumerableArguments.Length > 0 && enumerableArguments[0].Value is int enumerableOptionValue ? (EnumerableOption)enumerableOptionValue : EnumerableConverter.DefaultOption
                                };
                                break;
                            }

                            default:
                                symbolMetadata = new ParameterSymbolMetadata(candidate, returnType, parameterName);
                                break;
                        }
                    }

                    symbolMetadata.Depth = depth;
                    parameterList.Add(symbolMetadata);
                }

                // get derived class from currentSymbol
                currentSymbol = currentSymbol.BaseType;
                depth++;
            } while (currentSymbol?.Equals(apiRequestBaseType, SymbolEqualityComparer.Default) == false);

            // reverse by depth to put base properties first but retain order within each depth
            foreach (var list in metadata.Properties.Values)
            {
                list.Sort((a, b) => b.Depth - a.Depth);
            }

            return metadata;
        }

        /// <summary>
        /// Gets the getter of a property, checking the properties it overrides if it doesn't declare one itself
        /// </summary>
        internal static IMethodSymbol FindGetter(IPropertySymbol property)
        {
            while (property != null)
            {
                if (property.GetMethod != null)
                {
                    return property.GetMethod;
                }

                property = property.OverriddenProperty;
            }

            return null;
        }

        /// <summary>
        /// Determines whether code inside a request class is able to read a member (and the method providing its value)
        /// </summary>
        /// <param name="compilation">The current compilation</param>
        /// <param name="requestType">The request class the member would be read from</param>
        /// <param name="member">The property or method to check</param>
        /// <param name="valueMethod">The getter of the property, or the method itself</param>
        internal static bool IsAccessibleFrom(Compilation compilation, INamedTypeSymbol requestType, ISymbol member, IMethodSymbol valueMethod)
        {
            // instance members are read through "this", which affects whether protected members can be used
            var throughType = member.IsStatic ? null : requestType;

            return compilation.IsSymbolAccessibleWithin(member, requestType, throughType) && compilation.IsSymbolAccessibleWithin(valueMethod, requestType, throughType);
        }

        /// <summary>
        /// Returns whether a member is something a value can be read from using a simple expression.
        /// </summary>
        private static bool IsSupportedMember(ISymbol member) => member switch
        {
            IPropertySymbol property => !property.IsIndexer && property.ExplicitInterfaceImplementations.IsEmpty,
            IMethodSymbol method => method.MethodKind == MethodKind.Ordinary && !method.IsGenericMethod && method.Parameters.Length == 0,

            _ => false
        };

        /// <summary>
        /// Determines whether an attribute is a subclass of one of the attributes used to describe requests
        /// </summary>
        private static bool IsDerivedAttribute(AttributeData attribute, INamedTypeSymbol[] knownAttributes)
        {
            return attribute.AttributeClass != null && knownAttributes.Any(x => x != null && DerivesFrom(attribute.AttributeClass, x));
        }

        /// <summary>
        /// Gets the underlying enum type from a type symbol.
        /// If the type is an enum, returns the type itself.
        /// If the type is <see cref="Nullable{T}"/> where T is an enum, returns T.
        /// Otherwise, returns null.
        /// </summary>
        /// <param name="type">The <see cref="ITypeSymbol"/> to check</param>
        /// <returns>The underlying enum type, or null if not an enum</returns>
        private static ITypeSymbol GetUnderlyingEnumType(ITypeSymbol type)
        {
            // direct enum check
            if (type.TypeKind == TypeKind.Enum)
            {
                return type;
            }

            // nullable enum check (Nullable<T> where T is an enum)
            if (type is INamedTypeSymbol { IsGenericType: true } namedType &&
                namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
                namedType.TypeArguments[0].TypeKind == TypeKind.Enum)
            {
                return namedType.TypeArguments[0];
            }

            return null;
        }

        /// <summary>
        /// Determines if a type derives from another type
        /// </summary>
        /// <param name="type">The <see cref="ITypeSymbol"/> to check</param>
        /// <param name="baseType">The <see cref="ITypeSymbol"/> the <see cref="type"/> is supposed to inherit from</param>
        /// <returns><c>true</c> if <see cref="type"/> derives from <see cref="baseType"/>, else <c>false</c></returns>
        internal static bool DerivesFrom(ITypeSymbol type, ITypeSymbol baseType)
        {
            var classSymbol = type.BaseType;

            while (classSymbol != null)
            {
                if (classSymbol.Equals(baseType, SymbolEqualityComparer.Default))
                {
                    return true;
                }

                classSymbol = classSymbol.BaseType;
            }

            return false;
        }

        /// <summary>
        /// Determines whether the specified type will overwrite any generated methods.
        /// </summary>
        /// <param name="type">The type to check</param>
        /// <param name="baseType">The type to stop checking at</param>
        /// <returns><c>true</c> if the type will generate a member that hides a base implementation, otherwise <c>false</c></returns>
        private static bool WillHideOtherMembers(ITypeSymbol type, ISymbol baseType)
        {
            // if the type directly inherits from the base type, it will not overwrite any members
            if (type.BaseType?.Equals(baseType, SymbolEqualityComparer.Default) == true)
            {
                return false;
            }

            // otherwise, all derived types until the baseType must be abstract
            var next = type.BaseType;

            while (next?.Equals(baseType, SymbolEqualityComparer.Default) == false)
            {
                if (!next.IsAbstract)
                {
                    return true;
                }

                next = next.BaseType;
            }

            return false;
        }
    }
}
