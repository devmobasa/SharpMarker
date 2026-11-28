using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// One command's row on the Keybindings page: its label with the Modified, Conflict and Invalid badges and the default as a caption,
/// its chords as removable keycap chips with a + button, a reset button, an "Edit as text" button, and room under them for the
/// recorder, the conflict panel or the text editor. The row only draws; the page decides what each button does.
/// </summary>
internal sealed partial class KeybindingRow
{
    /// <summary>Rows at least this wide put the chips beside the label; narrower rows stack the label, chips and buttons.</summary>
    internal const double WideRowWidth = 600;

    private const double ChipColumnWidth = 320;

    private const double RowPaddingX = 16;

    private const double RowPaddingY = 12;

    private const double ChipSpacing = 6;

    private static double CaptionSize => CompanionTheme.Type.Description.Size;

    private static readonly Geometry Warning = Geometry.Parse( "M 6 1 L 11.5 10.5 L 0.5 10.5 Z M 6 4.5 L 6 7 M 6 8.75 L 6 8.8" );

    private readonly KeybindingsText _text;

    private readonly string _label;

    private readonly Grid _grid = new( );

    private readonly WrapPanel _chips = new( ) { ItemSpacing = ChipSpacing, LineSpacing = ChipSpacing };

    private readonly StackPanel _actions = new( ) { Orientation = Orientation.Horizontal, Spacing = 4 };

    private readonly StackPanel _inline = new( ) { IsVisible = false };

    private readonly StackPanel _below = new( ) { Spacing = CompanionTheme.Unit, IsVisible = false };

    private readonly TextBlock _caption = new( );

    private readonly TextBlock _detail = new( );

    private bool? _wide;

    internal KeybindingRow( CommandSpecification command, ConfiguratorText text )
    {
        _text = text.Keybindings;
        _label = text.Commands.Entries[command.Id].Label;
        Command = command;
        Suffix = KeybindingNames.Suffix( command.Id );
        var plus = KeybindingTheme.PlusGeometry;
        Add = KeybindingTheme.IconButton( KeybindingNames.OfSuffix( KeybindingNames.Add, Suffix ), _text.AddShortcut( _label ), plus );
        Reset = KeybindingTheme.IconButton( KeybindingNames.OfSuffix( KeybindingNames.Reset, Suffix ), _text.ResetShortcut( _label ),
            KeybindingTheme.ResetGeometry );

        EditText = KeybindingTheme.IconButton( KeybindingNames.OfSuffix( KeybindingNames.EditText, Suffix ), _text.EditShortcuts( _label ),
            KeybindingTheme.PencilGeometry, _text.EditAsText );

        Keep = new Button
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.Keep, Suffix ),
            Content = _text.Keep,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = KeybindingTheme.IconButtonSize,
            FontSize = CompanionTheme.Type.Body.Size,
            IsVisible = false
        };

        AutomationProperties.SetName( Keep, _text.KeepShortcut( _label ) );
        ToolTip.SetTip( Keep, _text.KeepTip );
        Container = new Border
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.Row, Suffix ),
            Padding = new Thickness( RowPaddingX, RowPaddingY ),
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            Child = new StackPanel { Children = { _grid, _below } }
        };

        ToolTip.SetTip( Container, _text.CommandId( command.Id.Value ) );
        Build( );
        BuildMenu( );
        Add.Click += ( _, _ ) => Record?.Invoke( this, null );
        Reset.Click += ( _, _ ) => ResetRequested?.Invoke( this );
        EditText.Click += ( _, _ ) => EditRequested?.Invoke( this );
        Keep.Click += ( _, _ ) => KeepRequested?.Invoke( this );
        Container.SizeChanged += ( _, args ) => Layout( args.NewSize.Width - 2 * RowPaddingX >= WideRowWidth );
        Add.AddHandler( InputElement.KeyDownEvent, Activated, Avalonia.Interactivity.RoutingStrategies.Tunnel );
    }

    internal CommandSpecification Command { get; }

    internal string Suffix { get; }

    internal Border Container { get; }

    internal Button Add { get; }

    internal Button Reset { get; }

    internal Button EditText { get; }

    internal Button Keep { get; }

    internal Border Modified { get; private set; } = new( );

    internal Border Conflict { get; private set; } = new( );

    internal Border Invalid { get; private set; } = new( );

    internal KeybindingEntry? Entry { get; private set; }

    internal Action<KeybindingRow, int?>? Record { get; set; }

    internal Action<KeybindingRow, int>? RemoveRequested { get; set; }

    internal Action<KeybindingRow>? ResetRequested { get; set; }

    internal Action<KeybindingRow>? EditRequested { get; set; }

    internal Action<KeybindingRow>? KeepRequested { get; set; }

    /// <summary>Enter on the + button or a chip activates it when the key goes down, so its repeats must not be taken as a chord.</summary>
    internal PhysicalKey? ActivationKey { get; private set; }

    private void Activated( object? sender, KeyEventArgs args ) => ActivationKey = args.Key == Key.Enter ? args.PhysicalKey : null;

    /// <summary>Shows the row's issue: an unsupported binding as Invalid, otherwise a collision as Conflict.</summary>
    internal void ShowIssue( string message, bool invalid, bool conflict )
    {
        Invalid.IsVisible = invalid;
        Conflict.IsVisible = !invalid && conflict;
        _detail.Text = message;
        _detail.IsVisible = message.Length > 0;
        ShowBelow( );
        _detail.Foreground = invalid ? CompanionTheme.Brushes.Danger.Foreground : CompanionTheme.Brushes.Warning.Foreground;
        ToolTip.SetTip( Invalid, message );
        ToolTip.SetTip( Conflict, message );
    }

    /// <summary>Shows the "Keep it here" button, which the page offers for rows with file conflicts under the Conflicts filter.</summary>
    internal void ShowKeep( bool visible ) => Keep.IsVisible = visible;

    /// <summary>Puts focus on a chip, the one at <paramref name="index"/> or the last when there are fewer, or on the + button when there is none.</summary>
    internal void FocusChip( int index )
    {
        var faces = _chips
            .Children.OfType<Border>( )
            .Select( chip => chip.Child )
            .OfType<Grid>( )
            .SelectMany( grid => grid.Children.OfType<Button>( ) )
            .Where( button => button.Name?.StartsWith( KeybindingNames.Chip, StringComparison.Ordinal ) == true )
            .ToArray( );

        var target = faces.Length == 0 ? Add : faces[Math.Min( Math.Max( index, 0 ), faces.Length - 1 )];
        target.Focus( NavigationMethod.Tab );
    }

    /// <summary>True when the row already shows <paramref name="entry"/>, so a refresh can skip it.</summary>
    internal bool Shows( KeybindingEntry entry ) => Entry is { } shown &&
                                                     shown.Chords.SequenceEqual( entry.Chords ) &&
                                                     shown.Modified == entry.Modified &&
                                                     shown.Conflicts.Length == entry.Conflicts.Length &&
                                                     SameConflicts( shown, entry );

    private static bool SameConflicts( KeybindingEntry first, KeybindingEntry second ) => first
        .Conflicts.Zip( second.Conflicts )
        .All( pair => pair.First.Others.SequenceEqual( pair.Second.Others ) );

    private void Layout( bool wide )
    {
        if ( _wide == wide )
        {
            return;
        }

        _wide = wide;
        _grid.ColumnDefinitions = Columns( wide );
        _grid.RowDefinitions = new RowDefinitions( "Auto,Auto,Auto" );
        Place( _chips, wide ? 0 : 1, wide ? 1 : 0, 1 );
        Place( _actions, wide ? 0 : 2, wide ? 2 : 0, 1 );
        var gap = wide ? 0 : CompanionTheme.Unit;
        _chips.Margin = new Thickness( wide ? CompanionTheme.Unit : 0, gap, wide ? CompanionTheme.Unit : 0, 0 );
        _actions.Margin = new Thickness( 0, gap, 0, 0 );
        _chips.VerticalAlignment = wide ? VerticalAlignment.Center : VerticalAlignment.Top;
        _actions.VerticalAlignment = wide ? VerticalAlignment.Center : VerticalAlignment.Top;
        _actions.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private static ColumnDefinitions Columns( bool wide )
    {
        if ( wide )
        {
            return new ColumnDefinitions( FormattableString.Invariant( $"*,{ChipColumnWidth},Auto" ) );
        }

        return new ColumnDefinitions( "*" );
    }

    private static void Place( Control control, int row, int column, int span )
    {
        Grid.SetRow( control, row );
        Grid.SetColumn( control, column );
        Grid.SetColumnSpan( control, span );
    }

    private void Build( )
    {
        var labels = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var title = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = 4 };
        title.Children.Add( new TextBlock
        {
            Text = _label,
            FontSize = CompanionTheme.Type.Body.Size,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        } );

        Modified = Badge( KeybindingNames.OfSuffix( KeybindingNames.Modified, Suffix ), _text.Modified, CompanionTheme.Brushes.TextAccent,
            CompanionTheme.Brushes.Selected, null );
        var warning = CompanionTheme.Brushes.Warning.Foreground;
        Conflict = Badge( KeybindingNames.OfSuffix( KeybindingNames.Conflict, Suffix ), _text.Conflict, warning, CompanionTheme.Brushes.Warning.Fill,
            WarningMark( warning ) );
        var danger = CompanionTheme.Brushes.Danger;
        Invalid = Badge( KeybindingNames.OfSuffix( KeybindingNames.Invalid, Suffix ), _text.Invalid, danger.Foreground, danger.Fill,
            WarningMark( danger.Foreground ) );
        title.Children.Add( Modified );
        title.Children.Add( Conflict );
        title.Children.Add( Invalid );
        Hyprland.Name = KeybindingNames.OfSuffix( KeybindingNames.Hyprland, Suffix );
        title.Children.Add( Hyprland );
        _caption.Name = KeybindingNames.OfSuffix( KeybindingNames.Default, Suffix );
        _caption.FontSize = CaptionSize;
        _caption.Foreground = CompanionTheme.Brushes.TextMuted;
        _caption.TextWrapping = TextWrapping.Wrap;
        _caption.IsVisible = false;
        _detail.Name = KeybindingNames.OfSuffix( KeybindingNames.Detail, Suffix );
        _detail.FontSize = CaptionSize;
        _detail.TextWrapping = TextWrapping.Wrap;
        _detail.IsVisible = false;
        labels.Children.Add( title );
        labels.Children.Add( _caption );
        _actions.Children.Add( Keep );
        _actions.Children.Add( Reset );
        _actions.Children.Add( EditText );
        _grid.Children.Add( labels );
        _grid.Children.Add( _chips );
        _grid.Children.Add( _actions );
        _below.Children.Add( _detail );
        _below.Children.Add( _inline );
        _below.Children.Add( _dragHints );
        Layout( false );
    }

    private static Path WarningMark( IBrush stroke ) => new( )
    {
        Data = Warning,
        Width = 12,
        Height = 12,
        Stroke = stroke,
        StrokeThickness = 1.25,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round
    };

    private static Border Badge( string name, string text, IBrush foreground, IBrush fill, Control? mark )
    {
        var badge = SettingsLayout.Badge( text, foreground, fill, mark );
        badge.Name = name;
        badge.IsVisible = false;

        return badge;
    }
}
