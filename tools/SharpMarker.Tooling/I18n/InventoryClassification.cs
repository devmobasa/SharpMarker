using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Tooling;

/// <summary>Only syntax with an explicit non-display role is classified; neighbouring display expressions remain extraction debt.</summary>
internal static partial class InventoryClassification
{
    /// <summary>Class-name prefixes of the shipped typed catalogues; every other class's literals stay subject to classification.</summary>
    private static readonly string[] CataloguePrefixes = ["English", "SimplifiedChinese"];

    internal static string? Reason( ExpressionSyntax expression, string file )
    {
        if ( IsKeySpelling( expression ) )
        {
            return "D10 key spelling or mouse-button wire token in the parser, recorder or key table; chords stay invariant across languages.";
        }

        if ( IsToolbarSettingKey( expression ) )
        {
            return "Toolbar layout row's JSON key argument; its caption comes from the selected ToolbarLayoutsText table.";
        }

        if ( IsAvaloniaStyleToken( expression ) )
        {
            return "Avalonia pseudo-class selector passed directly to a theme or selector builder, not a displayed caption.";
        }

        if ( SettingsReason( expression, file ) is { } settings )
        {
            return settings;
        }

        if ( IsLayoutDefinition( expression ) )
        {
            return "Avalonia grid definition syntax; the argument defines track sizes, not text.";
        }

        if ( IsGeometryData( expression ) )
        {
            return "Avalonia geometry path data; the argument draws a vector and is not displayed as text.";
        }

        if ( IsFluentResourceKey( expression ) )
        {
            return "Avalonia Fluent resource lookup key in the typed brush/key table; captions outside its key collection remain debt.";
        }

        if ( IsMetadataAttribute( expression ) )
        {
            return "Attribute metadata, not a runtime display expression.";
        }

        if ( IsExceptionArgument( expression ) )
        {
            return "Exception diagnostic; user feedback is composed separately at the UI boundary.";
        }

        if ( IsLogArgument( expression ) )
        {
            return "ILogger diagnostic template or diagnostic argument.";
        }

        if ( IsIdentityConstant( expression, file ) )
        {
            return "Named identity or format token; display captions are owned by text areas.";
        }

        if ( IsCommandIdentity( expression ) )
        {
            return "CommandId constructor data is stable command identity; selected CommandText owns its display metadata.";
        }

        if ( IsTextCatalogue( expression ) )
        {
            return "Typed English or Simplified Chinese catalogue definition, selected for the runtime's immutable text snapshot.";
        }

        if ( IsCommandTable( expression, file ) )
        {
            return "English command table; SimplifiedChineseCommandText supplies the translation of each entry.";
        }

        if ( IsComparisonOperand( expression ) )
        {
            return "Comparison operand or constant pattern; this occurrence tests identity and produces no display text.";
        }

        if ( file.StartsWith( "src/SharpMarker.App/CommandLine/", StringComparison.Ordinal ) )
        {
            return "CLI owner: command-line output and parsing stay invariant English.";
        }

        return null;
    }

    private static bool IsMetadataAttribute( ExpressionSyntax expression )
    {
        var attribute = expression.Ancestors( ).OfType<AttributeSyntax>( ).FirstOrDefault( );
        var name = attribute?.Name.ToString( );

        return name is "JsonPropertyName" or "JsonDerivedType" or "JsonPolymorphic" or "LibraryImport" or "DllImport" or
            "SupportedOSPlatform" or "UnmanagedCallersOnly" or "Guid" or "InternalsVisibleTo" or "AssemblyMetadata" or "SettlesNothing";
    }

    private static bool IsExceptionArgument( ExpressionSyntax expression )
    {
        var argument = expression.Parent as ArgumentSyntax;
        if ( argument?.Parent?.Parent is not ObjectCreationExpressionSyntax creation )
        {
            return false;
        }

        return creation.Type.ToString( ).EndsWith( "Exception", StringComparison.Ordinal );
    }

    private static bool IsLogArgument( ExpressionSyntax expression )
    {
        if ( expression.Parent is not ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation } ||
             invocation.Expression is not MemberAccessExpressionSyntax member )
        {
            return false;
        }

        var receiver = member.Expression.ToString( );
        var name = member.Name.Identifier.ValueText;

        return receiver is "logger" or "_logger" &&
               name is "LogTrace" or "LogDebug" or "LogInformation" or "LogWarning" or "LogError" or "LogCritical";
    }

    private static bool IsIdentityConstant( ExpressionSyntax expression, string file )
    {
        var field = expression.Ancestors( ).OfType<FieldDeclarationSyntax>( ).FirstOrDefault( );
        var type = field?.Parent as ClassDeclarationSyntax;
        if ( field is null || type is null || !field.Modifiers.Any( SyntaxKind.ConstKeyword ) ||
             !type.Modifiers.Any( SyntaxKind.StaticKeyword ) )
        {
            return false;
        }

        // The Names directory is the repository's identity contract. LocalNames also contains old UI captions and is deliberately excluded.
        var variable = expression.Ancestors( ).OfType<VariableDeclaratorSyntax>( ).FirstOrDefault( );
        var name = variable?.Identifier.ValueText;
        if ( name is null || name.EndsWith( "Label", StringComparison.Ordinal ) || name.EndsWith( "Caption", StringComparison.Ordinal ) ||
             name.EndsWith( "Title", StringComparison.Ordinal ) || name.EndsWith( "Hint", StringComparison.Ordinal ) )
        {
            return false;
        }

        var text = expression as LiteralExpressionSyntax;
        var token = text?.Token.ValueText;

        var identity = type.Identifier.ValueText;
        if ( file.Contains( "/Names/", StringComparison.Ordinal ) && identity is "WidgetIds" or "WidgetKinds" or "NodeOwners" or "ValueFormats" )
        {
            return true;
        }

        var namedOwner = identity.EndsWith( "Names", StringComparison.Ordinal ) || identity is "CommandIds" or "JsonFields";
        var namedTokens = file.Contains( "/Names/", StringComparison.Ordinal ) && namedOwner;
        if ( IsExternalIdentityToken( file, identity, token ) )
        {
            return true;
        }

        return token is { Length: > 0 } && !token.Any( char.IsWhiteSpace ) && !char.IsUpper( token[0] ) &&
               (namedTokens || identity == "LocalNames");
    }

    private static bool IsExternalIdentityToken( string file, string identity, string? token )
    {
        if ( !file.Contains( "/Names/", StringComparison.Ordinal ) || token is not { Length: > 0 } )
        {
            return false;
        }

        if ( identity == "CliOptions" )
        {
            return token[0] == '-' && !token.Any( char.IsWhiteSpace );
        }

        return identity == "EnvironmentNames" &&
               token.All( character => char.IsAsciiLetterUpper( character ) || char.IsAsciiDigit( character ) || character == '_' );
    }

    private static bool IsCommandIdentity( ExpressionSyntax expression )
    {
        if ( expression.Parent is not ArgumentSyntax argument )
        {
            return false;
        }

        if ( argument.Parent?.Parent is ObjectCreationExpressionSyntax creation )
        {
            return creation.Type.ToString( ) is "CommandId" or "SharpMarker.Config.CommandId";
        }

        if ( argument.Parent?.Parent is not ImplicitObjectCreationExpressionSyntax implicitCreation ||
             implicitCreation.Parent is not EqualsValueClauseSyntax { Parent.Parent: VariableDeclarationSyntax declaration } )
        {
            return false;
        }

        return declaration.Type.ToString( ) is "CommandId" or "SharpMarker.Config.CommandId";
    }

    private static bool IsComparisonOperand( ExpressionSyntax expression ) =>
        expression.Parent is BinaryExpressionSyntax { RawKind: ( int ) SyntaxKind.EqualsExpression or ( int ) SyntaxKind.NotEqualsExpression } ||
        expression.Ancestors( ).OfType<ConstantPatternSyntax>( ).Any( );

}
