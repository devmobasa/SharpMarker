using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// Wayscriber's Pen feel popover under its chip: Smoothing with a preview of the next stroke, and for the Shape Pen, Shape detection.
/// A round stop before the bars is level 0 and each bar the next level, so every level is one click. The wheel over a setting steps
/// it, and ← and → step the last one used. Escape or a press outside closes it, and that press draws nothing; any other key
/// closes it and runs as a shortcut, so S still chooses the Shape Pen.
/// </summary>
internal sealed class PenFeelSurface( PenFeelContext app, Rect2 chip ) : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( SurfaceNames.PenFeel );

    private readonly ScrollAccumulator _wheel = new( );

    private (int Section, int Level)? _hover;

    private int _section;

    private DisplayNode? _node;

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.DismissOnOutsidePress | SurfaceTraits.Context |
                                   SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 50;

    public bool WantsKeys => true;

    public float CoordinateScale => SurfaceCoordinates.FitGrowth( app.ToolbarScale, app.Size,
        new( PenFeelLayout.Width + 2 * PenFeelLayout.OuterMargin, PenFeelLayout.Height( Sections ) ) );

    private Rect2 Chip => SurfaceCoordinates.Scale( chip, 1 / CoordinateScale );

    private int Sections => app.ShapePen ? 2 : 1;

    private Rect2 Panel => PenFeelLayout.Panel( Chip, SurfaceCoordinates.Scale( app.Size, 1 / CoordinateScale ), Sections );

    public bool Contains( Point2 point ) => Panel.Contains( point );

    public string Cursor( Point2 point ) => "default";

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Consume : Claim.None;

    public bool AllowsShortcuts( KeyEvent key ) => true;

    public Outcome? HandleCommand( string name )
    {
        app.Close( );

        return Outcome.Ignored;
    }

    public Outcome Handle( InputEvent input ) => input switch
    {
        PointerButton { Pressed: true, Button: MouseButton.Left } press => Press( press.Position ),
        PointerMoved moved => Hover( moved.Position ),
        PointerLeft => Hover( null ),
        Scrolled scroll => Wheel( scroll ),
        KeyEvent { Pressed: true } key => Key( key ),
        _ => Outcome.Consumed
    };

    private int Level( int section ) => section == 0 ? app.Smoothing : app.Detection;

    private static int Count( int section ) => section == 0 ? 6 : 4;

    private Outcome Set( int section, int level )
    {
        _section = section;

        return section == 0 ? app.SetSmoothing( Math.Clamp( level, 0, 6 ) ) : app.SetDetection( Math.Clamp( level, 0, 4 ) );
    }

    /// <summary>The setting and level a point picks: the Off stop is level 0, bar n level n.</summary>
    private (int Section, int Level)? StopAt( Point2 point )
    {
        var panel = Panel;
        for ( var section = 0; section < Sections; section++ )
        {
            if ( PenFeelLayout.LevelAt( panel, section, Count( section ), point ) is { } level )
            {
                return (section, level);
            }
        }

        return null;
    }

    private Outcome Press( Point2 point ) => StopAt( point ) is var (section, level) ? Set( section, level ) : Outcome.Consumed;

    private Outcome Hover( Point2? point )
    {
        _hover = point is { } at ? StopAt( at ) : null;

        return Outcome.Consumed;
    }

    private Outcome Wheel( Scrolled scroll )
    {
        var panel = Panel;
        for ( var section = 0; section < Sections; section++ )
        {
            if ( PenFeelLayout
                .Section( panel, section )
                .Contains( scroll.Position ) )
            {
                var steps = _wheel.Take( scroll );

                return steps == 0 ? Outcome.Consumed : Set( section, Level( section ) + steps );
            }
        }

        return Outcome.Consumed;
    }

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape )
        {
            app.Close( );

            return Outcome.Consumed;
        }

        if ( app.HandleForwardedShortcut( key ) is { } forwarded )
        {
            return forwarded;
        }

        if ( key.Key is KeyCode.ArrowLeft or KeyCode.ArrowRight )
        {
            var section = Math.Min( _section, Sections - 1 );

            return Set( section, Level( section ) + (key.Key == KeyCode.ArrowRight ? 1 : -1) );
        }

        // Shift, Control, Alt and Super alone (keysyms 0xffe1 to 0xffee) start a chord; they keep the popover open.
        if ( ( uint ) key.Key is >= 0xffe1 and <= 0xffee )
        {
            return Outcome.Consumed;
        }

        app.Close( );

        return Outcome.Ignored;
    }

    private string? _nodeLanguage;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var chip = Chip;
        var panel = Panel;
        var above = panel.Bottom <= chip.Top;
        var meters = ImmutableArray.CreateBuilder<PenFeelMeter>( Sections );
        var smoothing = Math.Clamp( app.Smoothing, 0, 6 );
        var text = app.UiText.PenFeel;
        meters.Add( new( text.SmoothingLabel, text.Smoothing[smoothing].Name, text.Smoothing[smoothing].Hint, smoothing, 6, Hovered( 0 ),
            PenFeel.RawPreview, PenFeel.SmoothedPreviews[smoothing] ) );

        if ( app.ShapePen )
        {
            var detection = Math.Clamp( app.Detection, 0, 4 );
            meters.Add( new( text.DetectionLabel, text.Detection[detection].Name, text.Detection[detection].Hint, detection, 4, Hovered( 1 ),
                [], [] ) );
        }

        var caret = Math.Clamp( chip.Center.X, panel.Left + 16, panel.Right - 16 );
        var visual = new PenFeelVisual( panel, caret, above, meters.MoveToImmutable( ) ) { Title = app.UiText.Paint.PenFeel };
        if ( _node?.Payload is not PenFeelVisual shown || _nodeLanguage != app.UiText.Language ||
             shown.Panel != visual.Panel ||
             shown.CaretX != visual.CaretX ||
             shown.Title != visual.Title ||
             !shown.Meters.SequenceEqual( visual.Meters ) )
        {
            // The node reaches the chip, for the caret, and past the panel, for its shadow.
            var bounds = new Rect2( panel.Left - 8, MathF.Min( panel.Top, chip.Bottom ) - 8, panel.Right + 8, MathF.Max( panel.Bottom, chip.Top ) + 8 );
            _node = new( new( NodeLayer.Overlay, Id.Value, 0 ), bounds, NodeSpace.Screen, visual );
            _nodeLanguage = app.UiText.Language;
        }

        builder.Add( _node );
    }

    private int? Hovered( int section ) => _hover is var (hovered, level) && hovered == section ? level : null;

    public long? NextDeadline( long now ) => null;
}
