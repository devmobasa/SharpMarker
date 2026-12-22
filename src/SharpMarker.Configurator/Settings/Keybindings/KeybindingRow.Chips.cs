using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingRow
{
    private const double ChipPaddingX = 8;

    private const double RemoveSize = 20;

    private const double RecorderPaddingX = 12;

    private TextBlock _recorderText = new( );

    private TextBlock _recorderError = new( );

    private TextBlock _recorderHint = new( );

    /// <summary>True while the chip area shows the recorder instead of the chips.</summary>
    internal bool IsRecording { get; private set; }

    /// <summary>Shows the row's current state: the Modified badge, the default caption, the reset button and the chips.</summary>
    internal void Show( KeybindingEntry entry )
    {
        Entry = entry;
        Modified.IsVisible = entry.Modified;
        _caption.Text = _text.DefaultCaption( DefaultText( entry ) );
        _caption.IsVisible = entry.Modified;
        Reset.IsEnabled = entry.Modified;
        ToolTip.SetTip( Reset, _text.ResetDefault( DefaultText( entry ) ) );
        if ( !IsRecording )
        {
            Chips( entry );
        }
    }

    /// <summary>Replaces the chips with the recording prompt and returns the focusable pill that holds it.</summary>
    internal Border BeginRecording( )
    {
        IsRecording = true;
        _recorderText = new TextBlock
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.RecorderText, Suffix ),
            Text = _text.Waiting,
            FontSize = CompanionTheme.Type.Body.Size,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            Foreground = CompanionTheme.Brushes.TextAccent,
            VerticalAlignment = VerticalAlignment.Center
        };

        _recorderHint = new TextBlock
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.RecorderHint, Suffix ),
            Text = _text.RecordingPrompt,
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = CompanionTheme.Brushes.TextMuted,
            VerticalAlignment = VerticalAlignment.Center
        };

        _recorderError = new TextBlock
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.RecorderError, Suffix ),
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = CompanionTheme.Brushes.Warning.Foreground,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false
        };

        var pill = KeybindingTheme.Keycap( new StackPanel
        {
            Margin = new Thickness( RecorderPaddingX, 0 ),
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _recorderText }
        }, accent: true );

        pill.Name = KeybindingNames.OfSuffix( KeybindingNames.Recorder, Suffix );
        pill.Focusable = true;
        pill.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetName( pill, _text.RecordingName( _label ) );
        _chips.Children.Clear( );
        _chips.Children.Add( pill );
        _chips.Children.Add( _recorderHint );
        _chips.Children.Add( _recorderError );

        return pill;
    }

    internal void SetPreview( string text )
    {
        _recorderText.Text = text == _text.RecordingPrompt ? _text.Waiting : text;
        _recorderError.IsVisible = false;
        _recorderHint.IsVisible = true;
    }

    internal void SetError( string text )
    {
        _recorderError.Text = text;
        _recorderError.IsVisible = true;
        _recorderHint.IsVisible = false;
    }

    /// <summary>Puts the chips back after recording ended.</summary>
    internal void EndRecording( )
    {
        IsRecording = false;
        if ( Entry is { } entry )
        {
            Chips( entry );
        }
    }

    /// <summary>Shows one control under the row's chips, such as the conflict panel, or nothing when it is null.</summary>
    internal void ShowInline( Control? content )
    {
        _inline.Children.Clear( );
        _inline.IsVisible = content is not null;
        if ( content is not null )
        {
            _inline.Children.Add( content );
        }

        ShowBelow( );
    }

    /// <summary>Shows the area under the row only while it holds the issue text or an inline panel, so an idle row has no gap below it.</summary>
    private void ShowBelow( )
    {
        _below.IsVisible = _detail.IsVisible || _inline.IsVisible || _dragHints.IsVisible;
        _below.Margin = new Thickness( 0, _below.IsVisible ? CompanionTheme.Unit : 0, 0, 0 );
    }

    private string DefaultText( KeybindingEntry entry ) => entry.Defaults.IsEmpty ? _text.NoDefault : string.Join( " / ", entry.DefaultLabels );

    private void Chips( KeybindingEntry entry )
    {
        _chips.Children.Clear( );
        var displays = entry.Labels;
        for ( var index = 0; index < displays.Length; index++ )
        {
            _chips.Children.Add( Chip( displays[index], index ) );
        }

        if ( displays.IsEmpty )
        {
            _chips.Children.Add( new TextBlock
            {
                Name = KeybindingNames.OfSuffix( KeybindingNames.Unbound, Suffix ),
                Text = _text.NoShortcut,
                FontSize = CompanionTheme.Type.Body.Size,
                Foreground = CompanionTheme.Brushes.TextFaint,
                VerticalAlignment = VerticalAlignment.Center
            } );
        }

        _chips.Children.Add( Add );
    }

    private Border Chip( string display, int index )
    {
        var face = new Button
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.Chip, Suffix, index ),
            Theme = CompanionTheme.Kit.GhostButton,
            Padding = new Thickness( ChipPaddingX, 0, 4, 0 ),
            Height = KeybindingTheme.ChipHeight - 3,
            Content = KeybindingTheme.KeycapText( display )
        };

        AutomationProperties.SetName( face, _text.ChipName( display, _label ) );
        ToolTip.SetTip( face, _text.ChipTip );
        face.Click += ( _, _ ) => Record?.Invoke( this, index );
        face.KeyDown += ( _, args ) => Deleted( args, index );
        face.AddHandler( InputElement.KeyDownEvent, Activated, Avalonia.Interactivity.RoutingStrategies.Tunnel );

        var remove = KeybindingTheme.IconButton( KeybindingNames.OfSuffix( KeybindingNames.RemoveChip, Suffix, index ),
            _text.RemoveItem( _text.ChipName( display, _label ) ), KeybindingTheme.CloseGeometry, _text.RemoveItem( display ) );
        remove.Width = RemoveSize;
        remove.Height = RemoveSize;
        remove.Margin = new Thickness( 0, 0, 3, 0 );
        remove.Click += ( _, _ ) => RemoveRequested?.Invoke( this, index );

        var content = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,Auto" ) };
        content.Children.Add( face );
        Grid.SetColumn( remove, 1 );
        content.Children.Add( remove );

        return KeybindingTheme.Keycap( content );
    }

    private void Deleted( KeyEventArgs args, int index )
    {
        if ( args.Key != Key.Delete )
        {
            return;
        }

        args.Handled = true;
        RemoveRequested?.Invoke( this, index );
    }
}
