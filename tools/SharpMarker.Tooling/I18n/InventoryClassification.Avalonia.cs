using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Tooling;

internal static partial class InventoryClassification
{
    private static bool IsAvaloniaStyleToken( ExpressionSyntax expression )
    {
        if ( expression is not LiteralExpressionSyntax literal || !literal.Token.ValueText.StartsWith( ':' ) ||
             expression.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax arguments } argument ||
             arguments.Arguments.IndexOf( argument ) != 0 || arguments.Parent is not InvocationExpressionSyntax call )
        {
            return false;
        }

        if ( call.Expression is IdentifierNameSyntax { Identifier.ValueText: "State" or "Part" } )
        {
            var owner = expression.Ancestors( ).OfType<ClassDeclarationSyntax>( ).FirstOrDefault( )?.Identifier.ValueText;

            return owner is "SettingsTheme";
        }

        if ( call.Expression is not MemberAccessExpressionSyntax member )
        {
            return false;
        }

        return member is { Expression: IdentifierNameSyntax { Identifier.ValueText: "ThemeStyles" }, Name.Identifier.ValueText: "State" or "Part" } ||
               member.Name.Identifier.ValueText == "Class" && IsSelectorReceiver( member.Expression );
    }

    private static bool IsSelectorReceiver( ExpressionSyntax expression ) => expression switch
    {
        IdentifierNameSyntax { Identifier.ValueText: "selector" } => true,
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } =>
            member.Name.Identifier.ValueText is "OfType" or "Template" or "Nesting" && IsSelectorReceiver( member.Expression ),
        _ => false
    };

    private static bool IsLayoutDefinition( ExpressionSyntax expression ) =>
        expression.Parent is ArgumentSyntax { Parent.Parent: ObjectCreationExpressionSyntax creation } &&
        creation.Type.ToString( ) is "ColumnDefinitions" or "RowDefinitions";

    private static bool IsGeometryData( ExpressionSyntax expression ) =>
        expression.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } &&
        call.Expression is MemberAccessExpressionSyntax
        {
            Expression: IdentifierNameSyntax { Identifier.ValueText: "Geometry" },
            Name.Identifier.ValueText: "Parse"
        };

    private static bool IsFluentResourceKey( ExpressionSyntax expression )
    {
        var collection = expression.Ancestors( ).OfType<CollectionExpressionSyntax>( ).FirstOrDefault( );
        if ( collection?.Parent is not ArgumentSyntax { Parent: TupleExpressionSyntax tuple } argument ||
             tuple.Arguments.IndexOf( argument ) != 1 || tuple.Parent is not YieldStatementSyntax )
        {
            return false;
        }

        var method = tuple.Ancestors( ).OfType<MethodDeclarationSyntax>( ).FirstOrDefault( );

        return method is { Identifier.ValueText: "FluentBrushes", ReturnType: GenericNameSyntax generic } &&
               generic.Identifier.ValueText == "IEnumerable" &&
               generic.TypeArgumentList.Arguments.SingleOrDefault( ) is TupleTypeSyntax shape &&
               shape.Elements.Count == 2 && shape.Elements[0].Type.ToString( ) == "IBrush" &&
               shape.Elements[1].Type is ArrayTypeSyntax { ElementType: PredefinedTypeSyntax element } &&
               element.Keyword.ValueText == "string";
    }
}
