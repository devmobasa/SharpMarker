using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Tooling;

internal static partial class InventoryClassification
{
    private static bool IsKeySpelling( ExpressionSyntax expression )
    {
        var owner = expression.Ancestors( ).OfType<ClassDeclarationSyntax>( ).FirstOrDefault( )?.Identifier.ValueText;
        var method = expression.Ancestors( ).OfType<MethodDeclarationSyntax>( ).FirstOrDefault( )?.Identifier.ValueText;
        var field = expression.Ancestors( ).OfType<VariableDeclaratorSyntax>( ).FirstOrDefault( )?.Identifier.ValueText;
        if ( expression is not LiteralExpressionSyntax literal )
        {
            return false;
        }

        var token = literal.Token.ValueText;
        if ( owner == "KeyChords" && method == "Token" )
        {
            return token is "Escape" or "Tab" or "Enter" or "Backspace" or "Space" or "Delete" or "Up" or "Down" or "Left" or "Right" or
                "PageUp" or "PageDown" or "Home" or "End" or "Menu" or "=" or "-" or "," or "/" or ";" or "'" or "`" or "[" or "]" or "\\";
        }

        if ( owner is "KeyChords" or "KeybindingRecorder" or "KeybindingSyntax" &&
             method is "TryParseChord" or "PreviewText" or "BuildDisplayLabel" )
        {
            return token is "Ctrl" or "Shift" or "Alt" or "Super";
        }

        if ( owner != "MouseButtonNames" )
        {
            return false;
        }

        return field == "Labels" && token is "Mouse Back" or "Mouse Forward" or "Mouse Extra 1" or "Mouse Extra 2" or "Mouse Extra 3" or
                   "Mouse Extra 4" or "Stylus Primary" or "Stylus Secondary" ||
               field == "PrimaryNames" && token is "MouseLeft" or "MouseRight" or "MouseMiddle" or "MousePrimary" or "MouseSecondary";
    }

    private static bool IsToolbarSettingKey( ExpressionSyntax expression )
    {
        if ( expression.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax arguments } argument ||
             arguments.Arguments.IndexOf( argument ) != 1 || arguments.Parent is not ImplicitObjectCreationExpressionSyntax )
        {
            return false;
        }

        var owner = expression.Ancestors( ).OfType<ClassDeclarationSyntax>( ).FirstOrDefault( )?.Identifier.ValueText;
        var field = expression.Ancestors( ).OfType<VariableDeclaratorSyntax>( ).FirstOrDefault( )?.Identifier.ValueText;

        return owner == "ToolbarLayoutSettings" && field == "Rows";
    }
}
