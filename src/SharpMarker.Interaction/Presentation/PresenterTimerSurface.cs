using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Presentation;

/// <summary>The time a presenter has left: its label and its phase, painted in its own colour and shape.</summary>
public sealed record TimerVisual( string Label, TimerPhase Phase );

/// <summary>
/// The timer's chip in its corner, clear of the other chrome. It stays while presenting, which is when it matters, and leaves with what reviews or captures the
/// page. A click starts or pauses it; a right-click opens its menu. Its node is a new one only when what it says changes, once a second while it runs.
/// </summary>
internal sealed class PresenterTimerSurface( IPresenterTimerContext app ) : ISurface
{
    internal const string Name = "presenter-timer";

    private const float Width = 104;

    private const float Height = 36;

    private const float Margin = 8;

    private bool _pressed;

    private DisplayNode? _node;

    private (Rect2 Bounds, int Seconds, TimerPhase Phase) _built;

    private Rect2? _chip;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.Permanent;

    public int StackOrder => 20;

    public bool WantsKeys => false;

    /// <summary>Where the chip rests; the floating badge keeps clear of it.</summary>
    internal Rect2? Resting => _chip;

    public bool Contains( Point2 point ) => _chip?.Contains( point ) == true;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        switch ( input )
        {
            case InteractionCanceled or FocusChanged { Gained: false }:
                _pressed = false;

                return Outcome.Ignored;
            case PointerButton { Button: MouseButton.Right, Pressed: true } right when _chip is { } chip && chip.Contains( right.Position ):
                return app.OpenStatusMenu( ChromeMenuNames.Timer, chip );
            case PointerButton { Button: MouseButton.Left } left:
                return Click( left );
            case Tick tick:
                app.Timer.Tick( tick.Timestamp );

                return Outcome.Ignored;
            default:
                return Outcome.Ignored;
        }
    }

    private Outcome Click( PointerButton button )
    {
        if ( button.Pressed )
        {
            _pressed = Contains( button.Position );

            return _pressed ? Outcome.Consumed : Outcome.Ignored;
        }

        var clicked = _pressed && Contains( button.Position );
        _pressed = false;

        return clicked ? app.Execute( CommandNames.PausePresenterTimer ) : Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        _chip = Place( );
        if ( _chip is not { } chip )
        {
            return;
        }

        var (seconds, phase) = app.Timer.Reading;
        var shown = (chip, seconds, phase);
        if ( _node is null || shown != _built )
        {
            _built = shown;
            var visual = new TimerVisual( PresenterTimer.Format( seconds, phase ), phase );
            _node = new( new( NodeLayer.Overlay, Name, 0 ), chip, NodeSpace.Screen, visual );
        }

        builder.Add( _node );
    }

    private Rect2? Place( )
    {
        if ( !app.Timer.Shown || app.HidesPresentation )
        {
            return null;
        }

        var size = app.Size;
        var corner = app.StatusBarOptions.TimerPosition;
        var left = corner is BadgePosition.TopRight or BadgePosition.BottomRight ? size.Width - Margin - Width : Margin;
        var top = corner is BadgePosition.BottomLeft or BadgePosition.BottomRight ? size.Height - Margin - Height : Margin;
        var home = new Rect2( left, top, left + Width, top + Height );
        var shift = PanelPlacement.Clear( home, default, app.RestingObstaclesBesides( this ), size, false );

        return shift is { } clear ? home.Translate( clear ) : home;
    }

    public long? NextDeadline( long now ) => app.Timer.NextChange;
}

/// <summary>What the presenter timer uses.</summary>
internal interface IPresenterTimerContext : IPanelBasics, IPanelCommands, IChromeObstacles, IChromeMenus, IStatusChrome
{
    PresenterTimer Timer { get; }

    bool HidesPresentation { get; }
}
