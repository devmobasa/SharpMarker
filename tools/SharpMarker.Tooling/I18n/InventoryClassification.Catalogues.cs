using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Tooling;

internal static partial class InventoryClassification
{
    private const string CatalogueSuffix = "Text";

    private const string CommandFolder = "src/SharpMarker.Config/Commands/";

    private const string CommandTableClass = "CommandSpecifications";

    private const string GestureTextProperty = "HelpBindingOverride";

    private static bool IsTextCatalogue( ExpressionSyntax expression )
    {
        var type = expression
            .Ancestors( )
            .OfType<ClassDeclarationSyntax>( )
            .FirstOrDefault( );

        return IsLanguageCatalogue( type ) || IsLanguageInstance( expression ) || type is not null && IsForwardedCatalogueTable( expression, type );
    }

    /// <summary>A text class with one static instance for each language sets the texts in the initializers of these two properties only.</summary>
    private static bool IsLanguageInstance( ExpressionSyntax expression )
    {
        var property = expression
            .Ancestors( )
            .OfType<PropertyDeclarationSyntax>( )
            .FirstOrDefault( );
        if ( property?.Parent is not ClassDeclarationSyntax type || property.Initializer?.Contains( expression ) != true )
        {
            return false;
        }

        return property.Modifiers.Any( SyntaxKind.StaticKeyword ) && CataloguePrefixes.Contains( property.Identifier.ValueText ) &&
               type.Identifier.ValueText.EndsWith( CatalogueSuffix, StringComparison.Ordinal );
    }

    /// <summary>
    /// The English command table. The gesture texts that Help shows in place of a command's keys are left out, because
    /// SimplifiedChineseCommandText has no entry for them and each one needs a review.
    /// </summary>
    private static bool IsCommandTable( ExpressionSyntax expression, string file )
    {
        if ( !file.StartsWith( CommandFolder, StringComparison.Ordinal ) || IsGestureText( expression ) )
        {
            return false;
        }

        var type = expression
            .Ancestors( )
            .OfType<ClassDeclarationSyntax>( )
            .FirstOrDefault( );

        return type?.Identifier.ValueText == CommandTableClass;
    }

    private static bool IsGestureText( ExpressionSyntax expression ) => expression
        .Ancestors( )
        .OfType<AssignmentExpressionSyntax>( )
        .Any( assignment => assignment.Left is IdentifierNameSyntax { Identifier.ValueText: GestureTextProperty } );

    private static bool IsLanguageCatalogue( ClassDeclarationSyntax? type )
    {
        if ( type is null || !CataloguePrefixes.Any( prefix => type.Identifier.ValueText.StartsWith( prefix, StringComparison.Ordinal ) ) ||
             !type.Identifier.ValueText.EndsWith( CatalogueSuffix, StringComparison.Ordinal ) )
        {
            return false;
        }

        return type.BaseList?.Types.Any( IsTextBase ) == true;
    }

    private static bool IsTextBase( BaseTypeSyntax entry )
    {
        var name = entry.Type.ToString( );

        return name.EndsWith( CatalogueSuffix, StringComparison.Ordinal );
    }

    /// <summary>A flat static property belongs to the catalogue only when a sibling language passes it directly to its base constructor.</summary>
    private static bool IsForwardedCatalogueTable( ExpressionSyntax expression, ClassDeclarationSyntax table )
    {
        var property = expression
            .Ancestors( )
            .OfType<PropertyDeclarationSyntax>( )
            .FirstOrDefault( );
        if ( property is null || property.Parent != table || !property.Modifiers.Any( SyntaxKind.StaticKeyword ) ||
             !table.Modifiers.Any( SyntaxKind.StaticKeyword ) )
        {
            return false;
        }

        var constructors = CatalogueConstructors( table );

        return constructors.Any( constructor => HasBaseTableArgument( constructor, table.Identifier.ValueText, property.Identifier.ValueText ) );
    }

    private static IEnumerable<ConstructorDeclarationSyntax> CatalogueConstructors( ClassDeclarationSyntax table )
    {
        var scope = table.Parent;
        if ( scope is null )
        {
            return [];
        }

        return scope
            .ChildNodes( )
            .OfType<ClassDeclarationSyntax>( )
            .Where( IsLanguageCatalogue )
            .SelectMany( type => type.Members.OfType<ConstructorDeclarationSyntax>( ) );
    }

    private static bool HasBaseTableArgument( ConstructorDeclarationSyntax constructor, string table, string property )
    {
        var initializer = constructor.Initializer;
        if ( initializer is null || !initializer.IsKind( SyntaxKind.BaseConstructorInitializer ) )
        {
            return false;
        }

        return initializer.ArgumentList.Arguments.Any( argument => IsTableArgument( argument, table, property ) );
    }

    private static bool IsTableArgument( ArgumentSyntax argument, string table, string property )
    {
        if ( argument.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax owner } access )
        {
            return false;
        }

        return owner.Identifier.ValueText == table && access.Name.Identifier.ValueText == property;
    }
}
