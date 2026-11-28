using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders the Keybindings page in the states a person meets: a file conflict, recording, the conflict panel, a modified row,
/// the shortcut token and the reset question. With <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> set, each frame is saved as a PNG.
/// </summary>
public sealed class KeybindingsScreenshotTests
{
    private const double ToolbarHeight = 230;

    [AvaloniaTheory]
    [InlineData( "conflicts" )]
    [InlineData( "recording" )]
    [InlineData( "recording-modifiers" )]
    [InlineData( "conflict-replace" )]
    [InlineData( "conflict-swap" )]
    [InlineData( "modified" )]
    [InlineData( "find" )]
    [InlineData( "reset-question" )]
    [InlineData( "text-editor" )]
    [InlineData( "narrow" )]
    [InlineData( "narrow-conflict" )]
    public async Task EachKeybindingStateRendersTheWholeWindow( string state )
    {
        await SettingsScreenshotTests.Render( "keybindings-" + state, async ( window, document ) =>
        {
            Arrange( window, document, state );
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            await Act( window, state );
        } );
    }

    private static void Arrange( EditorWindow window, ConfigurationDocument document, string state )
    {
        if ( state is "conflicts" )
        {
            var config = With( (Pen, ["Ctrl+K"]), (Undo, ["Ctrl+Shift+Alt+4"]), (ShapePen, ["Ctrl+Shift+Alt+4"]) );
            document.Update( current => current with { Keybindings = config.Keybindings, KeybindingOrder = config.KeybindingOrder } );
        }

        if ( state is "modified" or "reset-question" or "text-editor" or "narrow" )
        {
            var config = With( (Pen, ["F", "Ctrl+Shift+Alt+9"]), (ShapePen, []), (Undo, ["Ctrl+Alt+Z"]), (Palette, ["Ctrl+P", "F1"]) );
            document.Update( current => current with { Keybindings = config.Keybindings, KeybindingOrder = config.KeybindingOrder } );
        }

        if ( state is "narrow" or "narrow-conflict" )
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
        }

        window.Rebuild( );
    }

    private static async Task Act( EditorWindow window, string state )
    {
        if ( state is "recording" or "recording-modifiers" or "conflict-replace" or "conflict-swap" or "text-editor" or "narrow-conflict" )
        {
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, KeybindingNames.Search ), "pen tool" );
        }

        switch ( state )
        {
            case "conflicts":
                Click( window, KeybindingNames.Filter( KeybindingFilter.Conflicts ) );

                break;
            case "recording":
                Click( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );

                break;
            case "recording-modifiers":
                Click( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
                window.KeyPress( Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft, null );
                window.KeyPress( Key.LeftShift, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null );

                break;
            case "conflict-replace" or "narrow-conflict":
                Click( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
                window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );

                break;
            case "conflict-swap":
                Click( window, KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
                window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );

                break;
            case "find":
                Click( window, KeybindingNames.Find );
                window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );

                break;
            case "reset-question":
                Click( window, KeybindingNames.Filter( KeybindingFilter.Modified ) );
                Click( window, KeybindingNames.ResetShown );

                break;
            case "modified" or "narrow":
                Click( window, KeybindingNames.Filter( KeybindingFilter.Modified ) );

                break;
            case "text-editor":
                Click( window, KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
                SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ),
                    "F, Ctrl+Nonsense" );

                break;
        }

        if ( state is "narrow" or "narrow-conflict" )
        {
            await AboutWindowTests.Settle( );
            Scroll( window );
        }

        await AboutWindowTests.Settle( );
    }

    /// <summary>Scrolls the page past its toolbar, which fills a narrow window, to the rows below.</summary>
    private static void Scroll( EditorWindow window )
    {
        var page = window
            .GetVisualDescendants( )
            .OfType<ScrollViewer>( )
            .OrderByDescending( scroll => scroll.Extent.Height )
            .First( );

        page.Offset = new Avalonia.Vector( 0, ToolbarHeight );
    }

    private static void Click( Window window, string name ) => AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, name ) );
}
