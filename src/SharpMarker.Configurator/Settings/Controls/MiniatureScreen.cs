using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace SharpMarker.Configurator;

/// <summary>
/// A small 16:9 screen on which a position picker draws its places, with the other chrome drawn faintly where the draft puts it: a
/// dashed outline with the chrome's name. The outlines lie over the places but let the pointer through, so an overlap stays visible.
/// </summary>
internal sealed class MiniatureScreen : Border
{
    internal const string GhostInfix = "_ghost_";

    private const double ScreenRadius = 10;

    private const double GhostRadius = 4;

    private const double GhostFontSize = 9;

    private const double GhostLabelInset = 3;

    private const int GhostLayer = 1;

    private const double GhostDashLength = 3;

    private const double GhostGapLength = 2;

    private static readonly IBrush GhostFill = new SolidColorBrush( Color.FromArgb( 18, 255, 255, 255 ) ).ToImmutable( );

    private static readonly IBrush GhostEdge = new SolidColorBrush( Color.FromArgb( 110, 255, 255, 255 ) ).ToImmutable( );

    private readonly Dictionary<ScreenChrome, Panel> _ghosts = [];

    private readonly Dictionary<ScreenChrome, TextBlock> _captions = [];

    /// <param name="name">Names the ghosts: the ghost infix and the chrome after it.</param>
    internal MiniatureScreen( string name, PositionPickerText text )
    {
        Width = PositionMiniature.Width;
        Height = PositionMiniature.Height;
        Background = CompanionTheme.Brushes.Input;
        CornerRadius = new CornerRadius( ScreenRadius );
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Left;
        Surface = new Canvas { Width = PositionMiniature.Width, Height = PositionMiniature.Height };
        foreach ( var kind in Enum.GetValues<ScreenChrome>( ) )
        {
            AddGhost( name + GhostInfix + kind, kind, Label( kind, text ) );
        }

        Child = new Panel { Children = { Surface, Frame( ) } };
    }

    /// <summary>The drawing surface: places and the dragged toolbar go here, in screen coordinates.</summary>
    internal Canvas Surface { get; }

    /// <summary>
    /// Draws <paramref name="ghosts"/>, in the order the overlay gives way, and hides the chrome that is not among them. Where outlines
    /// overlap, only the first keeps its name, and none keeps it over <paramref name="subject"/>: the chosen place, or the toolbar.
    /// </summary>
    internal void ShowGhosts( IReadOnlyList<ChromeGhost> ghosts, Rect? subject )
    {
        foreach ( var ghost in _ghosts.Values )
        {
            ghost.IsVisible = false;
        }

        var named = new List<Rect>( );
        if ( subject is { } taken )
        {
            named.Add( taken );
        }

        foreach ( var (kind, bounds) in ghosts )
        {
            var ghost = _ghosts[kind];
            Place( ghost, bounds );
            ghost.IsVisible = true;
            _captions[kind].IsVisible = !named.Any( other => other.Intersects( bounds ) );
            named.Add( bounds );
        }
    }

    /// <summary>Puts <paramref name="control"/> at <paramref name="bounds"/> on the surface.</summary>
    internal static void Place( Control control, Rect bounds )
    {
        Canvas.SetLeft( control, bounds.X );
        Canvas.SetTop( control, bounds.Y );
        control.Width = bounds.Width;
        control.Height = bounds.Height;
    }

    /// <summary>The chrome's name inside its outline, cut short when the outline is too narrow for it.</summary>
    internal static TextBlock Caption( string label ) => new( )
    {
        Text = label,
        FontSize = GhostFontSize,
        Foreground = CompanionTheme.Brushes.TextMuted,
        TextTrimming = TextTrimming.CharacterEllipsis,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness( GhostLabelInset, 0 )
    };

    /// <summary>The name of a piece of chrome as the screen labels it.</summary>
    private static string Label( ScreenChrome kind, PositionPickerText text ) => kind switch
    {
        ScreenChrome.Toolbar => text.Toolbar,
        ScreenChrome.ZoomPill => text.ZoomPill,
        ScreenChrome.StatusBar => text.StatusBar,
        ScreenChrome.InputHud => text.InputHud,
        _ => text.Badge
    };

    /// <summary>A hidden ghost on the surface: a dashed outline with the chrome's name, above the places and out of the pointer's way.</summary>
    private void AddGhost( string name, ScreenChrome kind, string label )
    {
        var outline = new Rectangle
        {
            Fill = GhostFill,
            Stroke = GhostEdge,
            StrokeThickness = 1,
            // DashStyle subscribes to this observable list; a static list would root every old rendering dispatcher.
            StrokeDashArray = [GhostDashLength, GhostGapLength],
            RadiusX = GhostRadius,
            RadiusY = GhostRadius
        };

        var caption = Caption( label );
        var ghost = new Panel { Name = name, IsHitTestVisible = false, IsVisible = false, ZIndex = GhostLayer };
        ghost.Children.Add( outline );
        ghost.Children.Add( caption );
        AutomationProperties.SetName( ghost, label );
        _ghosts.Add( kind, ghost );
        _captions.Add( kind, caption );
        Surface.Children.Add( ghost );
    }

    /// <summary>A hairline around the screen, drawn over what is on it.</summary>
    private static Border Frame( ) => new( )
    {
        BorderBrush = CompanionTheme.Brushes.BorderStrong,
        BorderThickness = new Thickness( 1 ),
        CornerRadius = new CornerRadius( ScreenRadius ),
        IsHitTestVisible = false
    };
}
