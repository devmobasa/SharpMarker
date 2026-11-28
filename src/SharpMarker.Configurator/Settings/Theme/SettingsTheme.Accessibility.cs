using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;

namespace SharpMarker.Configurator;

internal static partial class SettingsTheme
{
    /// <summary>Fluent resolves these resources from the editor, including the TextBox inside a numeric control.</summary>
    private static void ApplyTextFlyoutText( Window window, ControlsText text )
    {
        window.Resources[LocalNames.CutText] = text.Cut;
        window.Resources[LocalNames.CopyText] = text.Copy;
        window.Resources[LocalNames.PasteText] = text.Paste;
    }

    /// <summary>Fluent supplies English scrollbar names in its template; the Settings owner supplies the selected ones.</summary>
    private static void ApplyScrollBarText( Window window, ControlsText text )
    {
        var parts = new (string Part, string Name)[]
        {
            (LocalNames.LineUp, text.ScrollLineUp),
            (LocalNames.LineDown, text.ScrollLineDown),
            (LocalNames.PageUp, text.ScrollPageUp),
            (LocalNames.PageDown, text.ScrollPageDown)
        };

        foreach ( var (part, name) in parts )
        {
            var style = new Style( selector => selector
                .OfType<ScrollBar>( )
                .PropertyEquals( Visual.IsVisibleProperty, true )
                .Template( )
                .Name( part ) );
            style.Setters.Add( new Setter( AutomationProperties.NameProperty, name ) );
            window.Styles.Add( style );
        }

        var thumb = new Style( selector => selector
            .OfType<ScrollBar>( )
            .PropertyEquals( Visual.IsVisibleProperty, true )
            .Template( )
            .OfType<Thumb>( ) );
        thumb.Setters.Add( new Setter( AutomationProperties.NameProperty, text.ScrollPosition ) );
        window.Styles.Add( thumb );
    }
}

file static class LocalNames
{
    internal const string CutText = "StringTextFlyoutCutText";

    internal const string CopyText = "StringTextFlyoutCopyText";

    internal const string PasteText = "StringTextFlyoutPasteText";

    internal const string LineUp = "PART_LineUpButton";

    internal const string LineDown = "PART_LineDownButton";

    internal const string PageUp = "PART_PageUpButton";

    internal const string PageDown = "PART_PageDownButton";
}
