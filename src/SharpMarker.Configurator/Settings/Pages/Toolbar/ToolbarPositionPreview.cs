using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// The toolbar's place on a miniature screen, beside the other chrome drawn faintly where the draft puts it. Dragging the toolbar, or
/// pressing anywhere on the screen to bring it there, sets both position fractions in whole percents, kept on the screen; the
/// sliders above it stay the precise and keyboard way to set them.
/// </summary>
internal sealed class ToolbarPositionPreview : Border
{
    internal const string ToolbarSuffix = "_toolbar";

    private const double ToolbarRadius = 4;

    private const double ToolbarFillOpacity = 0.27;

    private static readonly IBrush ToolbarFill = new ImmutableSolidColorBrush( ColorMath.WithAlpha( CompanionTheme.Kit.Palette.Accent, ToolbarFillOpacity ) );

    private readonly MiniatureScreen _screen;

    private readonly Action<float, float> _move;

    private ToolbarConfig _toolbar = new( );

    private ToolbarDrag? _drag;

    private sealed record ToolbarDrag( TopLevel Root, Point Origin, Vector Grab );

    /// <param name="name">Names the preview; the toolbar and the ghosts are named after it.</param>
    /// <param name="move">Receives the horizontal and vertical fractions a drag puts the toolbar at.</param>
    internal ToolbarPositionPreview( string name, PositionPickerText text, Action<float, float> move )
    {
        _move = move;
        Name = name;
        _screen = new MiniatureScreen( name, text );
        Toolbar = new Border
        {
            Name = name + ToolbarSuffix,
            Background = ToolbarFill,
            BorderBrush = CompanionTheme.Brushes.Accent,
            BorderThickness = new Thickness( 1 ),
            CornerRadius = new CornerRadius( ToolbarRadius ),
            Child = MiniatureScreen.Caption( text.Toolbar )
        };

        _screen.Surface.Children.Add( Toolbar );
        _screen.Cursor = new Cursor( StandardCursorType.SizeAll );
        Child = _screen;
        PointerPressed += OnPressed;
        PointerMoved += OnMoved;
        PointerReleased += ( _, _ ) => _drag = null;
        PointerCaptureLost += ( _, _ ) => _drag = null;
    }

    /// <summary>The toolbar as the screen draws it.</summary>
    internal Border Toolbar { get; }

    /// <summary>Shows the toolbar and the other chrome where <paramref name="config"/> puts them.</summary>
    internal void Show( AppConfig config )
    {
        _toolbar = config.Toolbar;
        _screen.ShowGhosts( PositionMiniature.Ghosts( config, ScreenChrome.Toolbar ), ToolbarBounds( ) );
        MiniatureScreen.Place( Toolbar, ToolbarBounds( ) );
    }

    private Rect ToolbarBounds( ) => PositionMiniature.Toolbar( _toolbar.PositionX, _toolbar.PositionY, _toolbar.Display );

    /// <summary>A press on the toolbar takes hold of it where it was pressed; a press elsewhere brings its centre there.</summary>
    private void OnPressed( object? sender, PointerPressedEventArgs args )
    {
        if ( !IsLeftPress( args ) )
        {
            return;
        }

        var point = args.GetPosition( _screen.Surface );
        var grab = Grip( point, ToolbarBounds( ) );
        var root = TopLevel.GetTopLevel( this );
        if ( root is null )
        {
            return;
        }

        var origin = _screen.Surface.TranslatePoint( default, root )!.Value;
        _drag = new( root, origin, grab );
        args.Pointer.Capture( this );
        args.Handled = true;
        MoveTo( point - grab );
    }

    /// <summary>Where the pointer holds the toolbar: the point pressed on it, or its centre for a press beside it.</summary>
    private static Vector Grip( Point point, Rect bounds )
    {
        if ( bounds.Contains( point ) )
        {
            return point - bounds.TopLeft;
        }

        return new Vector( bounds.Width / 2, bounds.Height / 2 );
    }

    private bool IsLeftPress( PointerPressedEventArgs args ) => args.GetCurrentPoint( this ).Properties.IsLeftButtonPressed;

    private void OnMoved( object? sender, PointerEventArgs args )
    {
        if ( _drag is { } drag )
        {
            // Editing can resize the save bar and scroll this row. Keep the gesture in its original window coordinates.
            var point = args.GetPosition( drag.Root );
            var relative = new Point( point.X - drag.Origin.X, point.Y - drag.Origin.Y );
            MoveTo( relative - drag.Grab );
        }
    }

    /// <summary>Puts the toolbar's top-left corner at <paramref name="topLeft"/>, as near as the screen allows.</summary>
    private void MoveTo( Point topLeft )
    {
        var (x, y) = PositionMiniature.ToolbarFractions( topLeft, _toolbar.Display );
        if ( (x, y) != (_toolbar.PositionX, _toolbar.PositionY) )
        {
            _move( x, y );
        }
    }
}
