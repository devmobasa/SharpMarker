using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private readonly Dictionary<PreviewShortcutAction, TextBlock> _shortcutChoices = [];

    private readonly TextBlock _localPassthrough = new( ) { TextWrapping = TextWrapping.Wrap };

    private Control ShortcutControls( )
    {
        var controls = new StackPanel { Spacing = ControlSpacing };
        if ( OperatingSystem.IsWindows( ) )
        {
            RefreshLocalShortcut( );
            controls.Children.Add( _localPassthrough );
        }

        foreach ( var action in Enum.GetValues<PreviewShortcutAction>( ) )
        {
            var choice = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            _shortcutChoices.Add( action, choice );
            Shortcuts.ResetChoice( action );

            controls.Children.Add( choice );
            controls.Children.Add( ShortcutButtons( action ) );
        }

        controls.Children.Add( new TextBlock
        {
            Text = OperatingSystem.IsWindows( )
                ? "Local shortcuts work while the canvas has focus. Global shortcuts work when another app has focus."
                : "Shortcut names follow macOS remapping. With Control/Command swapped, physical Command sends Control.",
            TextWrapping = TextWrapping.Wrap
        } );

        if ( _foregroundReturn.TwoWayF6 )
        {
            controls.Children.Add( new TextBlock
            {
                Text = "Two-way F6 is enabled. While the overlay passes clicks through, Wayscriber reserves F6 and the active app cannot use it.",
                TextWrapping = TextWrapping.Wrap
            } );
        }

        return controls;
    }

    private Control ShortcutButtons( PreviewShortcutAction action )
    {
        if ( action == PreviewShortcutAction.Toggle )
        {
            return Row( ("Record shortcut…", ( ) => Shortcuts.StartRecordingShortcut( action )),
                ("Apply shortcut", ( ) => _ = Shortcuts.ApplyShortcutAsync( action, Shortcuts.PendingShortcut( action ) )),
                ($"Use {Shortcuts.DisplayShortcut( PreviewShortcut.Default )}", ( ) => _ = Shortcuts.ApplyShortcutAsync( PreviewShortcut.Default )) );
        }

        var label = PreviewShortcuts.ShortcutLabel( action );

        return Row( ($"Record {label}…", ( ) => Shortcuts.StartRecordingShortcut( action )),
            ($"Apply {label}", ( ) => _ = Shortcuts.ApplyShortcutAsync( action, Shortcuts.PendingShortcut( action ) )),
            ($"Clear {label}", ( ) => _ = Shortcuts.ApplyShortcutAsync( action, null )) );
    }

    private void RefreshLocalShortcut( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            return;
        }

        var bindings = _session.Controller.Commands.Bindings( new( CommandIds.PresentTogglePassthrough ) );
        var keys = string.Join( " / ", bindings.Select( chord => chord.Display.Replace( "Super+", "Win+", StringComparison.Ordinal ) ) );
        _localPassthrough.Text = $"Pass through (local) · {(keys.Length == 0 ? "not set" : keys)}";
    }
}
