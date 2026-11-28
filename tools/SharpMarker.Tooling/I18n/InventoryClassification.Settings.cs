using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Tooling;

internal static partial class InventoryClassification
{
    private static string? SettingsReason( ExpressionSyntax expression, string file )
    {
        if ( IsInvariantDocumentDiagnostic( expression, file ) )
        {
            return "Explicit invariant document/setup diagnostic formatter for logs and CLI; windows consume the structured result.";
        }

        if ( IsSettingsControlIdentity( expression, file ) )
        {
            return "Settings control suffix/infix or stable field/group identity; selected text supplies its accessible caption separately.";
        }

        return null;
    }

    private static bool IsInvariantDocumentDiagnostic( ExpressionSyntax expression, string file )
    {
        var method = expression.Ancestors( ).OfType<MethodDeclarationSyntax>( ).FirstOrDefault( );
        var owner = method?.Parent as ClassDeclarationSyntax;
        if ( method is null || owner is null || !method.Modifiers.Any( SyntaxKind.StaticKeyword ) )
        {
            return false;
        }

        if ( file == "src/SharpMarker.Config/Settings/DocumentDiagnostics.cs" && owner.Identifier.ValueText == "DocumentDiagnostics" )
        {
            return method.Identifier.ValueText is "FormatInvariant" or "ExceptionInvariant" or "UnsupportedSchema" or "ReadFailed" or "WriteBlocked" or
                "FileIssue" or "Issues" or "Validation";
        }

        return file == "src/SharpMarker.Services/Integration/SetupDiagnostics.cs" && owner.Identifier.ValueText == "SetupDiagnostics" &&
            method.Identifier.ValueText is "FormatInvariant" or "FileStateInvariant" or "StatusInvariant" or "ProcessFailureInvariant";
    }

    private static bool IsSettingsControlIdentity( ExpressionSyntax expression, string file )
    {
        var variable = expression.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax value } ? value : null;
        var field = variable?.Parent?.Parent as FieldDeclarationSyntax;
        var owner = field?.Parent as ClassDeclarationSyntax;
        if ( variable is null || field is null || owner is null || !field.Modifiers.Any( SyntaxKind.ConstKeyword ) ||
             expression is not LiteralExpressionSyntax literal )
        {
            return false;
        }

        var token = literal.Token.ValueText;
        if ( token.Length == 0 || !token.All( character => char.IsAsciiLetterOrDigit( character ) || character is '_' or '.' or '-' ) )
        {
            return false;
        }

        var identity = owner.Identifier.ValueText;
        if ( file == "src/SharpMarker.Configurator/Names/RenderProfileFields.cs" && identity == "RenderProfileFields" ||
             file == "src/SharpMarker.Configurator/Names/SettingsGroupIds.cs" && identity == "SettingsGroupIds" )
        {
            return !char.IsUpper( token[0] ) && !IsCaptionField( variable.Identifier.ValueText );
        }

        var name = variable.Identifier.ValueText;
        var part = name.EndsWith( "Suffix", StringComparison.Ordinal ) || name.EndsWith( "Infix", StringComparison.Ordinal );

        return part && IsSettingsFileOf( file, identity ) &&
            identity is "ColorField" or "FontField" or "PathField" or "ListEditor" or "SliderField" or "ResetPrompt" or
                "ConfirmAction" or "PaletteCard" or "SlotCard" or "PresetRow";
    }

    private static bool IsSettingsFileOf( string file, string identity ) =>
        file.StartsWith( "src/SharpMarker.Configurator/Settings/", StringComparison.Ordinal ) &&
        file.EndsWith( "/" + identity + ".cs", StringComparison.Ordinal );

    private static bool IsCaptionField( string name ) => name.EndsWith( "Caption", StringComparison.Ordinal ) ||
        name.EndsWith( "Label", StringComparison.Ordinal ) || name.EndsWith( "Title", StringComparison.Ordinal ) ||
        name.EndsWith( "Hint", StringComparison.Ordinal );
}
