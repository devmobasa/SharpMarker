using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// Measure mode: a ruler for rectangles on screen that captures nothing. A drag measures a region; without one, the window under the pointer
/// is outlined with its size, and a click measures it. The last measurement stays, with its size, until another drag replaces it; Escape,
/// a right click or the command's key again closes the ruler. Sizes are in the desktop's logical pixels, whatever the zoom.
/// </summary>
internal sealed class MeasureSurface( IMeasureContext app ) : ILocalizedCommandRefusal
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.Measure );

    private Point2? _anchor;

    private Point2 _pointer = app.Pointer;

    /// <summary>The last region measured, on screen.</summary>
    private Rect2? _measured;

    /// <summary>The whole logical size of the window last measured, as the compositor told it; null for a dragged region.</summary>
    private Size2? _measuredSize;

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 60;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Ruler.CloseTheRulerFirst;

    public Outcome? HandleCommand( string name ) => name == CommandNames.ToggleMeasure ? app.EndMeasure( ) : null;

    public bool Contains( Point2 point ) => true;

    public string Cursor( Point2 point ) => "crosshair";

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input ) => input switch
    {
        KeyEvent { Pressed: true } key => key.Key == KeyCode.Escape || app.MeasureBound( key ) ? app.EndMeasure( ) : Outcome.Consumed,
        PointerButton { Button: MouseButton.Right, Pressed: true } => app.EndMeasure( ),
        PointerButton { Button: MouseButton.Left } button => Button( button ),
        PointerMoved moved => Move( moved.Position ),
        InteractionCanceled or FocusChanged { Gained: false } => Drop( ),
        _ => Outcome.Consumed
    };

    private Outcome Button( PointerButton button )
    {
        _pointer = button.Position;
        if ( button.Pressed )
        {
            _anchor = button.Position;

            return Outcome.Consumed;
        }

        if ( _anchor is not { } anchor )
        {
            return Outcome.Consumed;
        }

        // How far the pointer travelled tells a drag from a click, so a thin drag measures a border or a gap.
        _anchor = null;
        var region = Rect2.FromPoints( anchor, button.Position );
        if ( MathF.Max( region.Width, region.Height ) >= RegionPickerSurface.MinimumSide )
        {
            _measured = region;
            _measuredSize = null;
        }
        else if ( app.WindowAt( button.Position ) is { } window )
        {
            _measured = window.Screen;
            _measuredSize = window.LogicalSize;
        }

        return Outcome.Consumed;
    }

    private Outcome Move( Point2 point )
    {
        _pointer = point;

        return Outcome.Consumed;
    }

    private Outcome Drop( )
    {
        _anchor = null;

        return Outcome.Consumed;
    }

    /// <summary>
    /// A size in the desktop's logical pixels: a window's whole size as the compositor told it, which may reach past this output, or else the
    /// region on screen without the zoom.
    /// </summary>
    private string Size( Rect2 region, Size2? window ) => window is { } whole
        ? $"{MathF.Round( whole.Width )} × {MathF.Round( whole.Height )}"
        : $"{MathF.Round( region.Width / app.Zoom )} × {MathF.Round( region.Height / app.Zoom )}";

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        // A drag shows what it measures; otherwise the last measurement, its size at its corner, or before one the window under the pointer.
        var dragging = _anchor is { } anchor ? Rect2.FromPoints( anchor, _pointer ) : ( Rect2? ) null;
        var window = dragging is null && _measured is null ? app.WindowAt( _pointer ) : null;
        var shown = dragging ?? _measured ?? window?.Screen;
        var size = dragging is not null ? null : _measured is not null ? _measuredSize : window?.LogicalSize;
        var legend = dragging is not null ? null :
            _measured is null ? app.UiText.Ruler.MeasureHint : app.UiText.Ruler.MeasureAgainHint;

        // A magnified window can reach past the output; keep the label at its visible corner without changing the measured size.
        var at = dragging is null && _measured is { } measured
            ?
            new Point2( Math.Clamp( measured.Right, 0, layout.Viewport.Width ), Math.Clamp( measured.Bottom, 0, layout.Viewport.Height ) )
            : shown is null
                ? ( Point2? ) null
                : _pointer;

        var chip = at is { } point ? SizeChipLayout.Place( point, layout.Viewport, null ) : null;
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Measure, 0 ), new( 0, 0, layout.Viewport.Width, layout.Viewport.Height ), NodeSpace.Screen,
            new ScreenRegionVisual( shown, legend, dragging is null && window is not null, shown is { } region ? Size( region, size ) : null, chip ) ) );
    }

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const string Measure = "measure";
}
