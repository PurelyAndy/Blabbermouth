using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Blabbermouth.Generators;

[Generator]
public sealed class SettingsPropertyGenerator : IIncrementalGenerator
{
    private const string SettingsTypeName = "global::Blabbermouth.Core.Settings";
    private static readonly DiagnosticDescriptor InvalidInitialValue = new(
        id: "BMG001",
        title: "Invalid initial value",
        messageFormat: "Initial value '{0}' is invalid: {1}",
        category: "Blabbermouth.Generators",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<IPropertySymbol?> properties = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is PropertyDeclarationSyntax property &&
                    property.Modifiers.Any(static modifier => modifier.IsKind(SyntaxKind.PartialKeyword)) &&
                    property.AccessorList is not null,
                static (ctx, _) =>
                {
                    PropertyDeclarationSyntax property = (PropertyDeclarationSyntax)ctx.Node;
                    return ctx.SemanticModel.GetDeclaredSymbol(property);
                })
            .Where(static symbol => symbol is not null &&
                symbol.IsStatic &&
                symbol.ContainingType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ==
                SettingsTypeName);

        IncrementalValueProvider<string> usingsInSettingsFile = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { Identifier.Text: "Settings" },
                static (ctx, _) =>
                {
                    var classDeclaration = (ClassDeclarationSyntax)ctx.Node;

                    if (ctx.SemanticModel.GetDeclaredSymbol(classDeclaration) is not { } symbol)
                    {
                        return null;
                    }

                    if (symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) != SettingsTypeName)
                    {
                        return null;
                    }

                    if (classDeclaration.SyntaxTree.GetRoot() is not CompilationUnitSyntax compilationUnit)
                    {
                        return null;
                    }

                    return string.Join("\n", compilationUnit.Usings.Select(u => u.ToFullString().Trim()));
                })
            .Where(static usings => !string.IsNullOrWhiteSpace(usings))
            .Collect()
            .Select(static (usings, _) => string.Join("\n", usings.Distinct()));

        IncrementalValueProvider<(Compilation Compilation, ImmutableArray<IPropertySymbol?> Properties, string Usings)> input =
            context.CompilationProvider.Combine(properties.Collect()).Combine(usingsInSettingsFile).Select((pair, _) => (pair.Left.Left, pair.Left.Right, pair.Right));

        context.RegisterSourceOutput(input, static (spc, source) =>
        {
            string generated = GenerateImplementation(spc, source.Compilation, source.Properties, source.Usings);

            if (!string.IsNullOrWhiteSpace(generated))
            {
                spc.AddSource("Settings.g.cs", generated);
            }
        });
    }

    private static string GenerateImplementation(SourceProductionContext context, Compilation compilation, ImmutableArray<IPropertySymbol?> symbols, string usings)
    {
        INamedTypeSymbol? defaultConstructorAttribute = compilation.GetTypeByMetadataName("Blabbermouth.Attributes.UseDefaultConstructorIfNullAttribute");
        INamedTypeSymbol? expressionAttribute = compilation.GetTypeByMetadataName("Blabbermouth.Attributes.InitialValueAttribute");
        INamedTypeSymbol? genericAttribute = compilation.GetTypeByMetadataName("Blabbermouth.Attributes.InitialValueAttribute`1");

        IPropertySymbol[] properties = symbols
            .Where(static symbol => symbol is not null)
            .Select(static symbol => symbol!)
            .ToArray();
        if (properties.Length == 0)
        {
            return string.Empty;
        }

        for (int i = 0; i < properties.Length; i++)
        {
            IPropertySymbol property = properties[i];

            AttributeData? initialValueAttribute = property.GetAttributes().FirstOrDefault(attribute =>
                SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, expressionAttribute));

            if (initialValueAttribute is not null)
            {
                ValidateInitialValueExpression(context, compilation, usings, property, initialValueAttribute, i);
            }
        }

        IEnumerable<string> generatedProperties = properties.Select(property =>
        {
            string typeName = property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                + (property is { NullableAnnotation: NullableAnnotation.Annotated, Type.IsReferenceType: true } ? "?" : string.Empty);

            bool defaultCtorIfNull = property.GetAttributes().Any(attribute =>
                SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, defaultConstructorAttribute));

            bool needsForgiving = !defaultCtorIfNull && property is { NullableAnnotation: not NullableAnnotation.Annotated, Type.IsReferenceType: true };
            string propertyName = property.Name;
            string settingKey = SymbolDisplay.FormatLiteral(ToCamelCase(propertyName), quote: true);
            string propertyAccessibility = GetAccessibilityText(property.DeclaredAccessibility);
            List<string> accessors = [];

            bool isString = typeName == "string";

            if (property.GetMethod is not null)
            {
                string accessorModifier = GetAccessorModifier(property.DeclaredAccessibility, property.GetMethod.DeclaredAccessibility);
                accessors.Add($"{accessorModifier}get => Get<{typeName}>({settingKey}){(defaultCtorIfNull ? $" ?? new {typeName}()" : isString ? " ?? string.Empty" : needsForgiving ? "!" : string.Empty)};");
            }

            if (property.SetMethod is not null)
            {
                string accessorModifier = GetAccessorModifier(property.DeclaredAccessibility, property.SetMethod.DeclaredAccessibility);
                string accessor = property.SetMethod.IsInitOnly ? "init" : "set";
                accessors.Add($"{accessorModifier}{accessor} => Set({settingKey}, value);");
            }

            return
                $$"""
                    {{propertyAccessibility}} static partial {{typeName}} {{propertyName}}
                    {
                        {{string.Join("\n        ", accessors)}}
                    }
                    private static bool Has{{propertyName}} => Has({{settingKey}});
                """;
        });

        IEnumerable<string> generatedInits = properties.Select(property =>
        {
            string typeName = property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                + (property is { NullableAnnotation: NullableAnnotation.Annotated, Type.IsReferenceType: true } ? "?" : string.Empty);
            string propertyName = property.Name;
            string settingKey = SymbolDisplay.FormatLiteral(ToCamelCase(propertyName), quote: true);

            AttributeData? initialValueAttribute = property.GetAttributes().FirstOrDefault(attribute =>
                SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, expressionAttribute) ||
                SymbolEqualityComparer.Default.Equals(attribute.AttributeClass?.OriginalDefinition, genericAttribute));

            string? initialValueExpression = null;

            if (initialValueAttribute is not null)
            {
                TypedConstant argument = initialValueAttribute.ConstructorArguments[0];

                initialValueExpression = SymbolEqualityComparer.Default.Equals(initialValueAttribute.AttributeClass, expressionAttribute)
                    ? argument.Value?.ToString()
                    : argument.ToCSharpString();
            }
            return
                $"""
                    if (!Has{propertyName})
                        {propertyName} = {initialValueExpression ?? (property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "string" ? "\"\"" : property is { NullableAnnotation: not NullableAnnotation.Annotated, Type.IsReferenceType: true } ? "new()" : "default!")};
                """;
        });

        return $$"""
namespace Blabbermouth.Core;

{{usings}}

public static partial class Settings
{
{{string.Join("\n\n", generatedProperties)}}

    private static void ApplyInitialValues()
    {
    {{string.Join("\n        ", generatedInits)}}
    }
}
""";
    }

    private static void ValidateInitialValueExpression(SourceProductionContext context, Compilation compilation, string usings, IPropertySymbol property, AttributeData attribute, int index)
    {
        if (attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Value is not string expression)
        {
            return;
        }

        string typeName = property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            + (property.Type is { NullableAnnotation: NullableAnnotation.Annotated, IsReferenceType: true } ? "?" : string.Empty);

        INamedTypeSymbol containingType = property.ContainingType;
        string namespaceName = containingType.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : $"namespace {containingType.ContainingNamespace.ToDisplayString()};";

        string accessibility = GetAccessibilityText(containingType.DeclaredAccessibility);
        string modifiers = containingType.IsStatic ? "static partial" : "partial";
        string methodName = $"__Blabbermouth_ValidateInitialValue_{index}";

        string source = $$"""
            #nullable enable
            
            {{usings}}
            
            {{namespaceName}}
            {{accessibility}} {{modifiers}} class {{containingType.Name}}
            {
                private static {{typeName}} {{methodName}}()
                {
                    return {{expression}};
                }
            }
            """;

        SyntaxTree tree = CSharpSyntaxTree.ParseText(source, (CSharpParseOptions?)compilation.SyntaxTrees.FirstOrDefault()?.Options);

        Compilation validationCompilation = compilation.AddSyntaxTrees(tree);

        Diagnostic? error = validationCompilation.GetDiagnostics()
            .FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Location.SourceTree == tree);

        if (error is not null)
        {
            Location location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;

            context.ReportDiagnostic(Diagnostic.Create(InvalidInitialValue, location, expression, error.GetMessage()));
        }
    }

    private static string GetAccessorModifier(Accessibility propertyAccessibility, Accessibility accessorAccessibility)
    {
        return propertyAccessibility == accessorAccessibility
            ? string.Empty
            : GetAccessibilityText(accessorAccessibility) + " ";
    }

    private static string GetAccessibilityText(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => "public",
        Accessibility.Private => "private",
        Accessibility.Protected => "protected",
        Accessibility.Internal => "internal",
        Accessibility.ProtectedAndInternal => "private protected",
        Accessibility.ProtectedOrInternal => "protected internal",
        _ => throw new InvalidOperationException($"Unsupported accessibility: {accessibility}"),
    };

    private static string ToCamelCase(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return char.ToLowerInvariant(value[0]) + value.Substring(1);
    }
}
