using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator;

/// <summary>
/// The spotlight's drawing, above the whole window in its overlay layer: a scrim that dims everything, the sidebar included, except a
/// rounded cut-out over the row; in the cut-out a faint lift, and around it an accent outline with a soft accent glow, so the row reads as
/// raised at full contrast. A still spotlight, for reduced motion, draws the row's outline and lift without the scrim. The layer takes no
/// input, and its opacity carries the fade, so a tick changes one number and never redraws.
/// </summary>
internal sealed class SpotlightLayer : Control
{
    private const byte ScrimAlpha = 120;

    private const byte LiftAlpha = 12;

    private const byte GlowAlpha = 110;

    private const double OutlineThickness = 1.5;

    private const double GlowBlur = 18;

    private static readonly IBrush ScrimBrush = new ImmutableSolidColorBrush( Color.FromArgb( ScrimAlpha, 0, 0, 0 ) );

    private static readonly IBrush LiftBrush = new ImmutableSolidColorBrush( Color.FromArgb( LiftAlpha, 255, 255, 255 ) );

    private static readonly IPen OutlinePen = new ImmutablePen( new ImmutableSolidColorBrush( CompanionTheme.Kit.Palette.Accent ), OutlineThickness );

    private static readonly BoxShadows Glow = new( new BoxShadow
    {
        Blur = GlowBlur,
        Color = Color.FromArgb( GlowAlpha, CompanionTheme.Kit.Palette.Accent.R, CompanionTheme.Kit.Palette.Accent.G, CompanionTheme.Kit.Palette.Accent.B )
    } );

    internal SpotlightLayer( )
    {
        Name = EditorNames.Spotlight;
        IsHitTestVisible = false;
        Focusable = false;

        // Decoration only: assistive technology follows the focused control in the row, not this layer.
        AutomationProperties.SetAccessibilityView( this, AccessibilityView.Raw );
    }

    /// <summary>The row the spotlight shows, or null when none shows.</summary>
    internal Control? Target { get; private set; }

    /// <summary>Whether the spotlight is the still outline of reduced motion, without the scrim.</summary>
    internal bool IsStill { get; private set; }

    internal void Show( Control target, bool still )
    {
        Hide( );
        Target = target;
        IsStill = still;
        target.LayoutUpdated += OnTargetLaidOut;
        InvalidateVisual( );
    }

    internal void Hide( )
    {
        if ( Target is null )
        {
            return;
        }

        Target.LayoutUpdated -= OnTargetLaidOut;
        Target = null;
        InvalidateVisual( );
    }

    /// <summary>The cut-out over the row in this layer's coordinates, cut to the part of the row its scrolling page shows; null when none shows.</summary>
    internal RoundedRect? Hole( )
    {
        if ( Target is null || Target.TranslatePoint( default, this ) is not { } origin )
        {
            return null;
        }

        var row = new Rect( origin, Target.Bounds.Size );
        var shown = ShownPart( Target, row );
        if ( shown is { Width: <= 0 } or { Height: <= 0 } )
        {
            return null;
        }

        return new RoundedRect( shown, CompanionTheme.Metrics.CardRadius );
    }

    /// <summary>Covers the whole overlay, so the scrim reaches every edge of the window.</summary>
    protected override Size MeasureOverride( Size availableSize ) => availableSize;

    public override void Render( DrawingContext context )
    {
        if ( Hole( ) is not { } hole )
        {
            return;
        }

        if ( !IsStill )
        {
            context.DrawGeometry( ScrimBrush, null, Scrim( hole ) );
        }

        context.DrawRectangle( LiftBrush, OutlinePen, hole, Glow );
    }

    /// <summary>The part of <paramref name="row"/> its page's viewport shows, or the whole row outside a scrolling page.</summary>
    private Rect ShownPart( Control target, Rect row )
    {
        if ( target.FindAncestorOfType<ScrollViewer>( ) is not { } scroll || scroll.TranslatePoint( default, this ) is not { } corner )
        {
            return row;
        }

        return row.Intersect( new Rect( corner, scroll.Bounds.Size ) );
    }

    private CombinedGeometry Scrim( RoundedRect hole )
    {
        var window = new RectangleGeometry( new Rect( Bounds.Size ) );
        var cut = new RectangleGeometry( hole.Rect ) { RadiusX = CompanionTheme.Metrics.CardRadius, RadiusY = CompanionTheme.Metrics.CardRadius };

        return new CombinedGeometry( GeometryCombineMode.Exclude, window, cut );
    }

    private void OnTargetLaidOut( object? sender, EventArgs args ) => InvalidateVisual( );
}
