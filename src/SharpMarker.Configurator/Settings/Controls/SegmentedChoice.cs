using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Two or three short choices share a strip; a narrow window or long translations use the same dropdown.</summary>
internal sealed class SegmentedChoice : Grid
{
    internal const double ControlWidth = 336;

    private const double MinimumWindowWidth = 900;

    private const double SegmentPadding = 4;

    private static readonly Geometry TransparentIcon = Geometry.Parse( "M1,1 H11 V11 H1 Z M1,1 L11,11 M1,6 L6,11 M6,1 L11,6" );

    private static readonly Geometry WhiteboardIcon = Geometry.Parse( "M1,1 H11 V11 H1 Z" );

    private static readonly Geometry BlackboardIcon = Geometry.Parse( "M1,1 H11 V11 H1 Z M3,3 H9 V9 H3 Z" );

    private static readonly Geometry PortraitIcon = Geometry.Parse( "M3,1 H9 V11 H3 Z" );

    private static readonly Geometry LandscapeIcon = Geometry.Parse( "M1,3 H11 V9 H1 Z" );

    private static readonly Geometry HiddenIcon = Geometry.Parse( "M1,1 L11,11 M1,11 L11,1" );

    private static readonly Geometry AutoIcon = Geometry.Parse( "M6,1 A5,5 0 1 0 6,11 A5,5 0 1 0 6,1 M6,1 V11" );

    private readonly ComboBox _combo;

    private readonly StackPanel _strip = new( ) { Orientation = Orientation.Horizontal };

    private readonly Border _track;

    private readonly List<ToggleButton> _buttons = [];

    private readonly QuietUpdate _quiet = new( );

    private TopLevel? _topLevel;

    private double _windowWidth;

    internal static FieldParts Wrap( Control control, FieldContext context, ChoiceText text )
    {
        if ( control is ComboBox combo && IsSegmentedSetting( context ) && combo.ItemCount is 2 or 3 )
        {
            return new( new SegmentedChoice( combo, context.Name, context.Key, text ), combo );
        }

        return new( control, control );
    }

    private static bool IsSegmentedSetting( FieldContext context ) => (context.Section, context.Key) is
        (SettingsCatalogNames.Overlay, LocalNames.DefaultMode ) or
        (SettingsCatalogNames.Pdf, LocalNames.Orientation ) or
        (SettingsCatalogNames.Toolbar, LocalNames.Display );

    internal SegmentedChoice( ComboBox combo, string name, string key, ChoiceText text )
    {
        _combo = combo;
        MaxWidth = ControlWidth;
        combo.HorizontalAlignment = HorizontalAlignment.Right;
        _track = CompanionTheme.Kit.SegmentTrack( _strip );
        _track.HorizontalAlignment = HorizontalAlignment.Right;
        Children.Add( combo );
        Children.Add( _track );
        foreach ( var token in combo.Items.OfType<string>( ) )
        {
            var label = ChoiceCaptions.Caption( key, token, text );
            var button = new ToggleButton
            {
                Name = name + NameParts.Separator + token,
                Content = SegmentLabel( token, label ),
                Theme = CompanionTheme.Kit.Segment,
                Padding = new Thickness( 2 * SegmentPadding, 0 ),
                Tag = token
            };

            SettingsLayout.Labelled( button, label );
            button.IsCheckedChanged += ( _, _ ) =>
            {
                if ( !_quiet.IsRunning && button.IsChecked == true )
                {
                    combo.SelectedItem = token;
                }
                else if ( !_quiet.IsRunning )
                {
                    ShowSelection( );
                }
            };

            _buttons.Add( button );
            button.KeyDown += ( _, args ) => OnSegmentKey( button, args );
            _strip.Children.Add( button );
        }

        combo.SelectionChanged += ( _, _ ) => ShowSelection( );
        AttachedToVisualTree += ( _, _ ) =>
        {
            _topLevel = TopLevel.GetTopLevel( this );
            _windowWidth = _topLevel?.Width ?? 0;
            if ( _topLevel is not null )
            {
                _topLevel.SizeChanged += OnWindowSize;
            }

            ShowSelection( );
        };

        DetachedFromVisualTree += ( _, _ ) =>
        {
            if ( _topLevel is not null )
            {
                _topLevel.SizeChanged -= OnWindowSize;
            }

            _topLevel = null;
        };
    }

    internal bool UsesSegments => _track.IsVisible;

    private void OnWindowSize( object? sender, SizeChangedEventArgs args )
    {
        _windowWidth = args.NewSize.Width;
        InvalidateMeasure( );
    }

    internal bool FocusChoice( ) => UsesSegments ? (_buttons.FirstOrDefault( button => button.IsChecked == true ) ?? _buttons[0]).Focus( ) : _combo.Focus( );

    private void OnSegmentKey( ToggleButton button, KeyEventArgs args )
    {
        if ( args.Key is not (Key.Left or Key.Right) )
        {
            return;
        }

        var step = args.Key == Key.Right ? 1 : -1;
        var index = (_buttons.IndexOf( button ) + step + _buttons.Count) % _buttons.Count;
        _buttons[index].IsChecked = true;
        _buttons[index].Focus( NavigationMethod.Directional );
        args.Handled = true;
    }

    protected override Size MeasureOverride( Size availableSize )
    {
        var wanted = _strip.Spacing * (_buttons.Count - 1) + _track.Padding.Left + _track.Padding.Right + 2 * _track.BorderThickness.Left;
        foreach ( var button in _buttons )
        {
            button.Measure( new Size( double.PositiveInfinity, double.PositiveInfinity ) );
            wanted += button.DesiredSize.Width;
        }

        var fit = _windowWidth >= MinimumWindowWidth && wanted <= Math.Min( availableSize.Width, ControlWidth );
        _track.IsVisible = fit;
        _combo.IsVisible = !fit;
        ShowSelection( );

        return base.MeasureOverride( availableSize );
    }

    private void ShowSelection( ) => _quiet.Run( CheckSelected );

    private void CheckSelected( )
    {
        foreach ( var button in _buttons )
        {
            button.IsChecked = Equals( button.Tag, _combo.SelectedItem );
        }
    }

    private static Control SegmentLabel( string token, string label )
    {
        var caption = new TextBlock { Text = label };
        var geometry = IconGeometry( token );
        if ( geometry is null )
        {
            return caption;
        }

        var icon = new Avalonia.Controls.Shapes.Path
        {
            Width = 10,
            Height = 10,
            Stroke = CompanionTheme.Brushes.Text,
            StrokeThickness = 1,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Data = geometry
        };

        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = SegmentPadding, Children = { icon, caption } };
    }

    private static Geometry? IconGeometry( string token ) => token switch
    {
        nameof( OverlayMode.Transparent ) => TransparentIcon,
        nameof( OverlayMode.Whiteboard ) or nameof( ToolbarDisplay.Full ) => WhiteboardIcon,
        nameof( OverlayMode.Blackboard ) => BlackboardIcon,
        nameof( PdfOrientation.Portrait ) => PortraitIcon,
        nameof( PdfOrientation.Landscape ) or nameof( ToolbarDisplay.Micro ) => LandscapeIcon,
        nameof( ToolbarDisplay.Hidden ) => HiddenIcon,
        nameof( PdfOrientation.Auto ) => AutoIcon,
        _ => null
    };
}

file static class LocalNames
{
    internal const string DefaultMode = "defaultMode";

    internal const string Orientation = "orientation";

    internal const string Display = "display";
}
