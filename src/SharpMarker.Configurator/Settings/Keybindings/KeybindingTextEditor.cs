using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// "Edit as text": a small editor under a row for the keys that cannot be recorded, such as a bare Escape or MouseExtra1. Chords are separated by
/// commas or new lines; parse errors show as the person types and block Apply.
/// </summary>
internal sealed class KeybindingTextEditor
{
    private const double EditorMinHeight = 32;

    private const double ButtonHeight = 28;

    private readonly KeybindingsText _text;

    private readonly Button _apply;

    private readonly TextBlock _error;

    private readonly TextBox _box;

    private ImmutableArray<string> _chords = [];

    internal KeybindingTextEditor( string suffix, IEnumerable<string> current, Action<ImmutableArray<string>> apply, Action cancel, KeybindingsText text )
    {
        _text = text;
        _box = new TextBox
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.TextEditor, suffix ),
            Text = string.Join( ", ", current ),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = EditorMinHeight,
            FontFamily = CompanionTheme.Type.Monospace,
            PlaceholderText = text.TextPlaceholder
        };

        SettingsLayout.Labelled( _box, text.TextLabel );
        _error = new TextBlock
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.TextError, suffix ),
            FontSize = CompanionTheme.Type.Description.Size,
            TextWrapping = TextWrapping.Wrap,
            Foreground = CompanionTheme.Brushes.Danger.Foreground
        };

        _apply = Action( KeybindingNames.OfSuffix( KeybindingNames.TextApply, suffix ), text.Apply, CompanionTheme.Kit.PrimaryButton );
        _apply.Click += ( _, _ ) => apply( _chords );

        var cancelButton = Action( KeybindingNames.OfSuffix( KeybindingNames.TextCancel, suffix ), text.Cancel, CompanionTheme.Kit.SecondaryButton );
        cancelButton.Click += ( _, _ ) => cancel( );

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { _apply, cancelButton } };
        View = new StackPanel { Spacing = CompanionTheme.Unit, Children = { _box, _error, buttons } };
        _box.TextChanged += ( _, _ ) => Parse( );
        View.AddHandler( InputElement.KeyDownEvent, ( _, args ) => Keyed( args, apply, cancel ), Avalonia.Interactivity.RoutingStrategies.Tunnel );
        Parse( );
    }

    internal StackPanel View { get; }

    internal TextBox Box => _box;

    private void Parse( )
    {
        var result = ChordList.Parse( _box.Text ?? "" );
        _chords = result.Chords;
        _error.Text = string.Join( '\n', result.Errors.Select( error => _text.TextProblem( error.Token, _text.Problem( error.Problem ) ) ) );
        _error.IsVisible = result.Errors.Length > 0;
        _apply.IsEnabled = result.Errors.IsEmpty;
    }

    private void Keyed( KeyEventArgs args, Action<ImmutableArray<string>> apply, Action cancel )
    {
        if ( args.Key == Key.Escape )
        {
            args.Handled = true;
            cancel( );

            return;
        }

        if ( args is { Key: Key.Enter, KeyModifiers: KeyModifiers.Control } && _apply.IsEnabled )
        {
            args.Handled = true;
            apply( _chords );
        }
    }

    private static Button Action( string name, string text, ControlTheme theme ) => new( )
    {
        Name = name,
        Content = text,
        Theme = theme,
        Height = ButtonHeight,
        FontSize = CompanionTheme.Type.Body.Size
    };
}
