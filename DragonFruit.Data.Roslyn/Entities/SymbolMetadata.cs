// DragonFruit.Data Copyright DragonFruit Network
// Licensed under the MIT License. Please refer to the LICENSE file at the root of this project for details

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DragonFruit.Data.Roslyn.Entities
{
    internal class SymbolMetadata
    {
        public SymbolMetadata(ISymbol symbol, ITypeSymbol returnType)
        {
            ReturnType = returnType;
            Symbol = symbol;
        }

        public int Depth { get; set; }

        public ISymbol Symbol { get; }
        public ITypeSymbol ReturnType { get; }

        public string Accessor
        {
            get
            {
                var name = SyntaxFacts.GetKeywordKind(Symbol.Name) != SyntaxKind.None ? $"@{Symbol.Name}" : Symbol.Name;
                var target = Symbol.IsStatic ? Symbol.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) : "this";

                return Symbol is IMethodSymbol ? $"{target}.{name}()" : $"{target}.{name}";
            }
        }

        public bool IsNullableValueType => ReturnType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

        public bool Nullable => !ReturnType.IsValueType || IsNullableValueType;
    }
}
