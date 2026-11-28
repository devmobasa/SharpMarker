using System.Collections.Immutable;
using Avalonia;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The chrome a miniature screen draws, in the order the overlay gives way: the toolbar stays where it is put, the zoom pill keeps the
/// configured corner, the status bar moves aside for both, the input HUD for those three, and the floating badge for all of them.
/// </summary>
internal enum ScreenChrome
{
    Toolbar, ZoomPill, StatusBar, InputHud, FloatingBadge
}

/// <summary>A piece of other chrome where the draft puts it, drawn faintly on a miniature screen.</summary>
internal readonly record struct ChromeGhost( ScreenChrome Kind, Rect Bounds );

/// <summary>
/// The geometry of the miniature screens: a 16:9 output with each piece of chrome at its configured place. Sizes are representative
/// rather than measured, since the overlay's chrome depends on its contents; overlaps show where the overlay moves one piece aside.
/// </summary>
internal static class PositionMiniature
{
    internal const double Width = 240;

    internal const double Height = 135;

    internal const double Margin = 6;

    /// <summary>The height of the status bar, the floating badge and the input HUD's row of chips.</summary>
    internal const double RowHeight = 18;

    private const double StatusBarWidth = 64;

    private const double BadgeWidth = 48;

    private const double InputHudWidth = 56;

    /// <summary>The input HUD's bottom row sits this far above the status bar's row, as the overlay keeps it above the status line.</summary>
    private const double InputHudLift = RowHeight + 4;

    private const double ZoomPillWidth = 52;

    private const double ZoomPillHeight = 12;

    private const double FullToolbarWidth = 84;

    private const double MicroToolbarWidth = 36;

    private const double ToolbarHeight = 16;

    private const double PercentScale = 100;

    /// <summary>Where <paramref name="subject"/> sits at <paramref name="place"/>.</summary>
    internal static Rect Place( ScreenChrome subject, PickerPlace place )
    {
        if ( subject == ScreenChrome.InputHud )
        {
            return InputHudPlace( place );
        }

        var width = subject switch
        {
            ScreenChrome.StatusBar => StatusBarWidth,
            ScreenChrome.ZoomPill => ZoomPillWidth,
            _ => BadgeWidth
        };
        var height = subject == ScreenChrome.ZoomPill ? ZoomPillHeight : RowHeight;
        var left = place.Column == PickerPlaces.LeftColumn ? Margin : Width - Margin - width;
        var top = place.Row == PickerPlaces.TopRow ? Margin : Height - Margin - height;

        return new Rect( left, top, width, height );
    }

    /// <summary>The toolbar where its stored fractions put it, by the overlay's rule: the fraction of the room left beside it.</summary>
    internal static Rect Toolbar( float x, float y, ToolbarDisplay display )
    {
        var width = ToolbarWidth( display );
        var left = Margin + x * HorizontalTravel( width );
        var top = Margin + y * VerticalTravel( );

        return new Rect( left, top, width, ToolbarHeight );
    }

    /// <summary>The stored fractions that put the toolbar's top-left corner at <paramref name="topLeft"/>, clamped and in whole percents.</summary>
    internal static (float X, float Y) ToolbarFractions( Point topLeft, ToolbarDisplay display )
    {
        var x = Fraction( topLeft.X - Margin, HorizontalTravel( ToolbarWidth( display ) ) );
        var y = Fraction( topLeft.Y - Margin, VerticalTravel( ) );

        return (x, y);
    }

    /// <summary>The other chrome the draft shows, where it puts it; <paramref name="subject"/> itself is left out.</summary>
    internal static ImmutableArray<ChromeGhost> Ghosts( AppConfig config, ScreenChrome subject )
    {
        var ghosts = ImmutableArray.CreateBuilder<ChromeGhost>( );
        var overlay = config.Overlay;
        if ( subject != ScreenChrome.Toolbar && IsToolbarShown( config.Toolbar ) )
        {
            ghosts.Add( new( ScreenChrome.Toolbar, Toolbar( config.Toolbar.PositionX, config.Toolbar.PositionY, config.Toolbar.Display ) ) );
        }

        if ( subject != ScreenChrome.ZoomPill && overlay.ShowZoomPill )
        {
            ghosts.Add( new( ScreenChrome.ZoomPill, Place( ScreenChrome.ZoomPill, PickerPlaces.Of( overlay.ZoomPillPosition ) ) ) );
        }

        if ( subject != ScreenChrome.StatusBar && overlay.ShowStatusBar )
        {
            ghosts.Add( new( ScreenChrome.StatusBar, Place( ScreenChrome.StatusBar, PickerPlaces.Of( overlay.StatusBarPosition ) ) ) );
        }

        if ( subject != ScreenChrome.InputHud && config.InputHud.Enabled )
        {
            ghosts.Add( new( ScreenChrome.InputHud, Place( ScreenChrome.InputHud, PickerPlaces.Of( config.InputHud.Position ) ) ) );
        }

        if ( subject != ScreenChrome.FloatingBadge && IsBadgeShown( overlay ) )
        {
            ghosts.Add( new( ScreenChrome.FloatingBadge, Place( ScreenChrome.FloatingBadge, PickerPlaces.Of( overlay.FloatingBadgePosition ) ) ) );
        }

        return ghosts.ToImmutable( );
    }

    /// <summary>The chrome that <paramref name="subject"/> moves aside for at <paramref name="place"/>: the first ghost before it that it overlaps.</summary>
    internal static ScreenChrome? MovesAsideFor( ScreenChrome subject, Rect place, IReadOnlyList<ChromeGhost> ghosts ) => ghosts
        .Where( ghost => IsInTheWay( ghost, subject, place ) )
        .Select( ghost => ( ScreenChrome? ) ghost.Kind )
        .Min( );

    private static bool IsInTheWay( ChromeGhost ghost, ScreenChrome subject, Rect place ) => ghost.Kind < subject && ghost.Bounds.Intersects( place );

    private static bool IsToolbarShown( ToolbarConfig toolbar ) => toolbar is { Enabled: true, Visible: true, Display: not ToolbarDisplay.Hidden };

    /// <summary>The badge shows while the status bar is hidden, or beside it when it is set to show always.</summary>
    private static bool IsBadgeShown( PresentationConfig overlay ) => overlay.ShowFloatingBadge && (overlay.FloatingBadgeAlways || !overlay.ShowStatusBar);

    private static Rect InputHudPlace( PickerPlace place )
    {
        var left = place.Column switch
        {
            PickerPlaces.LeftColumn => Margin,
            PickerPlaces.CenterColumn => (Width - InputHudWidth) / 2,
            _ => Width - Margin - InputHudWidth
        };

        var top = place.Row == PickerPlaces.TopRow ? Margin : Height - Margin - RowHeight - InputHudLift;

        return new Rect( left, top, InputHudWidth, RowHeight );
    }

    private static double ToolbarWidth( ToolbarDisplay display ) => display == ToolbarDisplay.Micro ? MicroToolbarWidth : FullToolbarWidth;

    private static double HorizontalTravel( double width ) => Width - 2 * Margin - width;

    private static double VerticalTravel( ) => Height - 2 * Margin - ToolbarHeight;

    private static float Fraction( double offset, double travel )
    {
        var fraction = Math.Clamp( offset / travel, 0, 1 );

        return ( float ) (Math.Round( fraction * PercentScale ) / PercentScale);
    }
}
