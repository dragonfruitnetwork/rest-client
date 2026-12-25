using System.Collections.Immutable;
using System.Linq;
using DragonFruit.Data.Requests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DragonFruit.Data.Roslyn
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class ApiRequestAnalyzer : DiagnosticAnalyzer
    {
        public static readonly DiagnosticDescriptor PartialClassRule = new("DA0001", "Partial class expected", "Class '{0}' should be marked as partial", "Design", DiagnosticSeverity.Error, isEnabledByDefault: true);
        public static readonly DiagnosticDescriptor NestedClassNotAllowedRule = new("DA0002", "Nested class not allowed", "Class '{0}' should not be nested", "Design", DiagnosticSeverity.Error, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor PropertyNoGetterRule = new("DA0003", "Property has no getter", "Property '{0}' has no accessible getter", "Design", DiagnosticSeverity.Warning, isEnabledByDefault: true);
        public static readonly DiagnosticDescriptor PropertyOrMethodNotInApiRequestRule = new("DA0004", "Property or Method not in ApiRequest", "'{0}' is not in an ApiRequest class", "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true);
        public static readonly DiagnosticDescriptor PropertyOrMethodInaccessibleRule = new("DA0005", "Property or Method is inaccessible", "'{0}' can't be read by the request class it would be sent with, so it will not be included in generated requests", "Design", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor MethodReturnsVoidRule = new("DA0006", "Method returns void", "Method '{0}' used to provide request values returns void", "Design", DiagnosticSeverity.Error, isEnabledByDefault: true);
        public static readonly DiagnosticDescriptor MethodHasParametersRule = new("DA0007", "Method has parameters", "Method '{0}' used to provide request values takes arguments", "Design", DiagnosticSeverity.Error, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor FileLocalClassRule = new("DA0008", "File-local class cannot be source-generated", "Class '{0}' is file-local, so its requests will be built using reflection instead of generated code", "Usage", DiagnosticSeverity.Info, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [
            PartialClassRule,
            NestedClassNotAllowedRule,
            PropertyNoGetterRule,
            PropertyOrMethodNotInApiRequestRule,
            PropertyOrMethodInaccessibleRule,
            MethodReturnsVoidRule,
            MethodHasParametersRule,
            FileLocalClassRule
        ];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterSyntaxNodeAction(AnalyzeClassDecl, SyntaxKind.ClassDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeMethodDecl, SyntaxKind.MethodDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzePropertyDecl, SyntaxKind.PropertyDeclaration);
        }

        private void AnalyzeClassDecl(SyntaxNodeAnalysisContext context)
        {
            if (context.Node is not ClassDeclarationSyntax classDeclarationNode)
            {
                return;
            }

            // check if class inherits from apiRequestType using type checking
            var classSymbol = context.SemanticModel.GetDeclaredSymbol(classDeclarationNode);
            var apiRequestType = context.Compilation.GetTypeByMetadataName(typeof(ApiRequest).FullName);

            if (classSymbol == null || !ApiRequestSourceGenerator.DerivesFrom(classSymbol, apiRequestType))
            {
                return;
            }

            // file-local classes can't be extended by generated code, so marking them as partial wouldn't help
            if (classSymbol.IsFileLocal)
            {
                if (!classSymbol.IsAbstract)
                {
                    context.ReportDiagnostic(Diagnostic.Create(FileLocalClassRule, classDeclarationNode.Identifier.GetLocation(), classDeclarationNode.Identifier.Text));
                }

                return;
            }

            // check if class is nested
            if (classDeclarationNode.Parent is ClassDeclarationSyntax)
            {
                context.ReportDiagnostic(Diagnostic.Create(NestedClassNotAllowedRule, classDeclarationNode.Identifier.GetLocation(), classDeclarationNode.Identifier.Text));
                return;
            }

            // check if class has partial keyword (and is not abstract)
            if (!classDeclarationNode.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword)) && !classDeclarationNode.Modifiers.Any(m => m.IsKind(SyntaxKind.AbstractKeyword)))
            {
                context.ReportDiagnostic(Diagnostic.Create(PartialClassRule, classDeclarationNode.Identifier.GetLocation(), classDeclarationNode.Identifier.Text));
            }

            // inherited members are only reported once for classes split over multiple declarations
            var firstDeclaration = classSymbol.DeclaringSyntaxReferences.FirstOrDefault();

            if (!classSymbol.IsAbstract && firstDeclaration != null && firstDeclaration.SyntaxTree == classDeclarationNode.SyntaxTree && firstDeclaration.Span == classDeclarationNode.Span)
            {
                ReportInaccessibleInheritedMembers(context, classDeclarationNode, classSymbol, apiRequestType);
            }
        }

        /// <summary>
        /// Reports members declared by base classes that the request class is unable to read (i.e. private members, or internal members from another assembly)
        /// </summary>
        private static void ReportInaccessibleInheritedMembers(SyntaxNodeAnalysisContext context, ClassDeclarationSyntax classDeclarationNode, INamedTypeSymbol classSymbol, INamedTypeSymbol apiRequestType)
        {
            var bodyAttributeSymbol = context.Compilation.GetTypeByMetadataName(typeof(RequestBodyAttribute).FullName);
            var parameterAttributeSymbol = context.Compilation.GetTypeByMetadataName(typeof(RequestParameterAttribute).FullName);

            for (var baseType = classSymbol.BaseType; baseType != null && !SymbolEqualityComparer.Default.Equals(baseType, apiRequestType); baseType = baseType.BaseType)
            {
                foreach (var member in baseType.GetMembers())
                {
                    if (!HasRequestAttribute(member, bodyAttributeSymbol, parameterAttributeSymbol))
                    {
                        continue;
                    }

                    var valueMethod = member switch
                    {
                        IPropertySymbol { IsIndexer: false } property => ApiRequestSourceGenerator.FindGetter(property),
                        IMethodSymbol { MethodKind: MethodKind.Ordinary } method => method,

                        _ => null
                    };

                    // private members of abstract classes are reported where they're declared, as every request using them is affected
                    if (valueMethod == null || IsHiddenFromDerivedClasses(member, valueMethod))
                    {
                        continue;
                    }

                    if (!ApiRequestSourceGenerator.IsAccessibleFrom(context.Compilation, classSymbol, member, valueMethod))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(PropertyOrMethodInaccessibleRule, classDeclarationNode.Identifier.GetLocation(), $"{baseType.Name}.{member.Name}"));
                    }
                }
            }
        }

        private static bool HasRequestAttribute(ISymbol symbol, INamedTypeSymbol bodyAttributeSymbol, INamedTypeSymbol parameterAttributeSymbol)
        {
            return symbol.GetAttributes().Any(a => a.AttributeClass != null && (a.AttributeClass.Equals(bodyAttributeSymbol, SymbolEqualityComparer.Default) || a.AttributeClass.Equals(parameterAttributeSymbol, SymbolEqualityComparer.Default)));
        }

        /// <summary>
        /// Determines whether a member can only be read by an abstract class.
        /// Requests are always built by a class deriving from it, none of which are able to read the member.
        /// </summary>
        private static bool IsHiddenFromDerivedClasses(ISymbol member, IMethodSymbol valueMethod)
        {
            return member.ContainingType.IsAbstract && (member.DeclaredAccessibility == Accessibility.Private || valueMethod.DeclaredAccessibility == Accessibility.Private);
        }

        private void AnalyzeMethodDecl(SyntaxNodeAnalysisContext context)
        {
            if (context.Node is not MethodDeclarationSyntax methodDeclarationSyntax)
            {
                return;
            }

            var symbol = context.SemanticModel.GetDeclaredSymbol(methodDeclarationSyntax);
            var bodyAttributeSymbol = context.Compilation.GetTypeByMetadataName(typeof(RequestBodyAttribute).FullName);
            var parameterAttributeSymbol = context.Compilation.GetTypeByMetadataName(typeof(RequestParameterAttribute).FullName);

            // check if symbol attributes are either body or parameter
            if (symbol == null || !HasRequestAttribute(symbol, bodyAttributeSymbol, parameterAttributeSymbol))
            {
                return;
            }

            // check for attributes (and null check symbol)
            if (!ApiRequestSourceGenerator.DerivesFrom(symbol.ContainingType, context.Compilation.GetTypeByMetadataName(typeof(ApiRequest).FullName)))
            {
                context.ReportDiagnostic(Diagnostic.Create(PropertyOrMethodNotInApiRequestRule, methodDeclarationSyntax.Identifier.GetLocation(), methodDeclarationSyntax.Identifier.Text));
                return;
            }

            // check the method can be used by the classes that build requests
            if (IsHiddenFromDerivedClasses(symbol, symbol))
            {
                context.ReportDiagnostic(Diagnostic.Create(PropertyOrMethodInaccessibleRule, methodDeclarationSyntax.Identifier.GetLocation(), methodDeclarationSyntax.Identifier.Text));
            }

            // check if method takes parameters
            if (methodDeclarationSyntax.ParameterList.Parameters.Any())
            {
                context.ReportDiagnostic(Diagnostic.Create(MethodHasParametersRule, methodDeclarationSyntax.Identifier.GetLocation(), methodDeclarationSyntax.Identifier.Text));
            }

            // check if method returns void
            if (methodDeclarationSyntax.ReturnType is PredefinedTypeSyntax { Keyword.ValueText: "void" })
            {
                context.ReportDiagnostic(Diagnostic.Create(MethodReturnsVoidRule, methodDeclarationSyntax.Identifier.GetLocation(), methodDeclarationSyntax.Identifier.Text));
            }
        }

        private void AnalyzePropertyDecl(SyntaxNodeAnalysisContext context)
        {
            if (context.Node is not PropertyDeclarationSyntax propertyDeclarationSyntax)
            {
                return;
            }

            var symbol = context.SemanticModel.GetDeclaredSymbol(propertyDeclarationSyntax);
            var bodyAttributeSymbol = context.Compilation.GetTypeByMetadataName(typeof(RequestBodyAttribute).FullName);
            var parameterAttributeSymbol = context.Compilation.GetTypeByMetadataName(typeof(RequestParameterAttribute).FullName);

            if (symbol == null || !HasRequestAttribute(symbol, bodyAttributeSymbol, parameterAttributeSymbol))
            {
                return;
            }

            if (!ApiRequestSourceGenerator.DerivesFrom(symbol.ContainingType, context.Compilation.GetTypeByMetadataName(typeof(ApiRequest).FullName)))
            {
                context.ReportDiagnostic(Diagnostic.Create(PropertyOrMethodNotInApiRequestRule, propertyDeclarationSyntax.Identifier.GetLocation(), propertyDeclarationSyntax.Identifier.Text));
                return;
            }

            // check for getter (which can be inherited when only the setter is overridden)
            var getter = ApiRequestSourceGenerator.FindGetter(symbol);

            if (getter == null)
            {
                context.ReportDiagnostic(Diagnostic.Create(PropertyNoGetterRule, propertyDeclarationSyntax.Identifier.GetLocation(), propertyDeclarationSyntax.Identifier.Text));
                return;
            }

            // check the property can be read by the classes that build requests
            if (IsHiddenFromDerivedClasses(symbol, getter))
            {
                context.ReportDiagnostic(Diagnostic.Create(PropertyOrMethodInaccessibleRule, propertyDeclarationSyntax.Identifier.GetLocation(), propertyDeclarationSyntax.Identifier.Text));
            }
        }
    }
}
