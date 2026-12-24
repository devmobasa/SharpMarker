using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// Zoom out, percentage, Zoom in, optional pan arrows and Reset in an authored corner. Buttons grow with its font and padding, and the status bar
/// stacks inward when they share a corner. By default, at 100% visibility follows the status bar; zoom and frozen pixels keep the pill visible.
/// A separate Frozen / Go live chip follows the pill where room permits. Delivery and toast controls temporarily hold their band.
/// </summary>
internal sealed partial class ZoomPillSurface( IZoomPillContext app ) : IDodging
{
    private static readonly string[] Commands = [CommandNames.ZoomOut, CommandNames.ZoomIn, CommandNames.ResetZoom];

    private string? _pressed;

    // The pill is on screen most of the time, so its nodes are rebuilt only when what they show changes.
    private DisplayNode[] _nodes = [];

    /// <summary>
    /// What the nodes show: the bounds, the zoom and its lock, the chip, the pill, the button pressed and the chrome revision for the options and
    /// language. The zoom is compared rather than the view revision, which counts every pan.
    /// </summary>
    private (Rect2 Bounds, float Zoom, bool Locked, Rect2? Chip, bool Pill, string? Pressed, long Chrome, int Pan) _built;

    public SurfaceId Id { get; } = new( SurfaceNames.ZoomPill );

    public SurfaceTraits Traits => SurfaceTraits.Chrome | SurfaceTraits.Permanent;

    public int StackOrder => 19;

    public bool WantsKeys => false;

    /// <summary>At 100% the pill leaves at least this much of the band to the status line, or steps aside.</summary>
    private const float StatusRoom = 120;

    internal bool HasControls => Shown && Pill;

    private bool Shown => IsWanted &&
                          app is { StatusBandBusy: false, ChromeHidesStatus: false };

    private bool Pill => app.ZoomPillVisible && (!app.StatusBarOptions.ZoomPillOnlyWhenZoomed || app.Zoom > 1 || app.IsChecked( CommandNames.ToggleFreeze ));

    /// <summary>The pill, with the Frozen chip beside it when it shows, slides aside as one; without the pill, the chip slides alone.</summary>
    public Rect2? Resting => !Shown ? null : !Pill ? Chip : Chip is { } chip ? Bounds.Union( chip ) : Bounds;

    /// <summary>How far the chrome is drawn and hit from where it rests while it slides aside from a stroke.</summary>
    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    private readonly List<Rect2> _obstacles = [];

    public IReadOnlyList<Rect2> Avoid => app.PillObstacles( this, _obstacles );

    /// <summary>
    /// The pill shows while zoomed and while a blur keeps the desktop frozen. At 100% it joins the status line when the band has
    /// room for both; on a narrower output the status line keeps the band. Hidden for this run, it leaves only the Frozen chip, where that fits.
    /// </summary>
    internal static bool Wanted( Size2 size, float zoom, bool status, bool frozen, bool pill ) =>
        !pill
            ? frozen && ChipBounds( size, false ) is not null
            : zoom > 1 ||
              frozen ||
              status &&
              PillBounds( size )
                  .Left -
              8 >=
              8 + StatusRoom;

    internal static Rect2 PillBounds( Size2 size ) => new( MathF.Max( 8, size.Width - 232 ), MathF.Max( 0, size.Height - 32 ), MathF.Max( 8, size.Width - 8 ),
        MathF.Max( 0, size.Height - 8 ) );

    /// <summary>
    /// The Frozen chip sits left of the pill, or in the pill's place while that is hidden. A band too narrow for it leaves it out; Escape
    /// and Ctrl+Shift+T still go live.
    /// </summary>
    internal static Rect2? ChipBounds( Size2 size, bool pill )
    {
        var band = PillBounds( size );
        var right = pill ? band.Left - 8 : band.Right;

        return right - 156 < 8 ? null : new( right - 156, band.Top, right, band.Bottom );
    }

    /// <summary>The zoom as the status line and the corner badge show it while the pill is hidden, in Wayscriber's words.</summary>
    internal static string Readout( float zoom, bool locked, ZoomText text ) => text.Readout( zoom, locked );

    /// <summary>The chip's "Frozen" label, then its Go live button.</summary>
    private static Rect2 ChipPart( Rect2 chip, int index ) => index == 0
        ? new( chip.Left + 4, chip.Top + 2, chip.Left + 70, chip.Bottom - 2 )
        : new( chip.Left + 70, chip.Top + 2, chip.Right - 2, chip.Bottom - 2 );

    private string? CommandAt( Point2 point )
    {
        var command = Pill &&
                      Part( 0 )
                          .Contains( point ) ? Commands[0] :
            Pill &&
            Part( 2 )
                .Contains( point ) ? Commands[1] :
            Pill &&
            Part( 3 )
                .Contains( point ) ? Commands[2] :
            Chip is { } chip &&
            ChipPart( chip, 1 )
                .Contains( point ) ? CommandNames.ReturnToTransparent : null;

        return command is not null &&
               app.Availability( command )
                   .Available
            ? command
            : null;
    }

    public bool Contains( Point2 point ) => Shown && (Pill && Bounds.Contains( point ) || Chip is { } chip && chip.Contains( point ));

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left && (CommandAt( point ) is not null || CanPressPan( point )) ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        var pan = HandlePan( input );
        if ( pan is { } handled )
        {
            return handled;
        }

        if ( input is PointerButton { Button: MouseButton.Right, Pressed: true } right && Contains( right.Position ) )
        {
            return app.OpenStatusMenu( ChromeMenuNames.Zoom, Bounds.Translate( Shift ) );
        }

        if ( input is not PointerButton { Button: MouseButton.Left } button || !Shown )
        {
            return Outcome.Ignored;
        }

        var hit = CommandAt( button.Position );
        if ( button.Pressed )
        {
            _pressed = hit;

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = null;

        return pressed is not null && pressed == hit ? app.Execute( pressed, new( app.Size.Width / 2, app.Size.Height / 2 ) ) : Outcome.Consumed;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( !Shown )
        {
            return;
        }

        var shown = (Bounds, app.Zoom, app.ZoomLocked, Chip, Pill, _pressed, app.Revisions.Chrome, PanState);
        if ( _nodes.Length == 0 || shown != _built )
        {
            _built = shown;
            _nodes = Nodes( shown.Chip, shown.Pill );
        }

        foreach ( var node in _nodes )
        {
            builder.Add( node );
        }

        BuildPanTooltip( builder );
    }

    /// <summary>
    /// Zoom out and Reset apply only while zoomed, and Zoom in only below the largest zoom; whatever cannot apply is greyed out.
    /// Every label is centred in its part. A hidden pill leaves the Frozen chip alone.
    /// </summary>
    private DisplayNode[] Nodes( Rect2? chip, bool shown )
    {
        var zoomed = app.Zoom > 1;
        var percent = app.UiText.Zoom.Percentage( app.Zoom, app.ZoomLocked );

        DisplayNode Node( string key, Rect2 bounds, WidgetVisual visual, bool styled = true )
        {
            visual = visual with { Centered = true, HelpStyle = styled ? StyleFor( visual.Enabled ) : null };

            return new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, visual );
        }

        DisplayNode[] pill = !shown
            ? []
            :
            [
                Node( LocalNames.ZoomPill, Bounds, new( WidgetKind.Panel, "" ) ),
                Node( LocalNames.ZoomPillOut, Part( 0 ), new( WidgetKind.Button, "−", zoomed, Pressed: _pressed == CommandNames.ZoomOut ) ),
                Node( LocalNames.ZoomPillValue, Part( 1 ), new( WidgetKind.Label, percent ) ),
                Node( LocalNames.ZoomPillIn, Part( 2 ), new( WidgetKind.Button, "+", app.Zoom < Viewport.MaxZoom, Pressed: _pressed == CommandNames.ZoomIn ) ),
                .. PanNodes( ),
                Node( LocalNames.ZoomPillReset, Part( 3 ), new( WidgetKind.ActionButton, app.UiText.Zoom.Reset, zoomed,
                     Pressed: _pressed == CommandNames.ResetZoom ) )
            ];

        return chip is not { } bounds
            ? pill
            :
            [
                Node( LocalNames.ZoomPillFrozen, bounds, new( WidgetKind.Panel, "" ), styled: false ),
                Node( LocalNames.ZoomPillFrozenLabel, ChipPart( bounds, 0 ), new( WidgetKind.Label, app.UiText.Zoom.Frozen ), styled: false ),
                Node( LocalNames.ZoomPillLive, ChipPart( bounds, 1 ),
                    new( WidgetKind.ActionButton, app.UiText.Zoom.GoLive, Pressed: _pressed == CommandNames.ReturnToTransparent ), styled: false ),
                .. pill
            ];
    }

    private const int PanButtonCount = 4;

    private static readonly (PanDirection Direction, string Key, string Arrow)[] PanButtons =
    [
        (PanDirection.Left, "zoom-pill:move-left", "←"),
        (PanDirection.Up, "zoom-pill:move-up", "↑"),
        (PanDirection.Down, "zoom-pill:move-down", "↓"),
        (PanDirection.Right, "zoom-pill:move-right", "→")
    ];

    private readonly ZoomPillPan _pan = new( app );

    private bool _panUserSeen = app.PillPanRelevant;

    private bool PanShown => (_panUserSeen || app.PillPanRelevant) && app.PillPanAvailable;

    internal bool PanControlsShown => HasControls && PanShown;

    public bool IsTransitioning => _pan.Active;

    public void SettleMotion( ) => _pan.Stop( );

    public void Reflow( )
    {
        _panUserSeen |= app.PillPanRelevant;
        _pan.Synchronize( );

        if ( !Shown || !Pill || !PanShown )
        {
            _pan.Stop( );
        }
    }

    private int PanState
    {
        get
        {
            var state = 0;
            for ( var index = 0; PanShown && index < PanButtons.Length; index++ )
            {
                if ( _pan.CanMove( PanButtons[index].Direction ) )
                {
                    state |= 1 << index;
                }
            }

            return state;
        }
    }

    private Rect2 PanPart( int index )
    {
        var bounds = Bounds;

        return FittedPart( bounds, _panEdges[index], _panEdges[index + 1] );
    }

    private int? PanAt( Point2 point )
    {
        for ( var index = 0; Shown && Pill && PanShown && index < PanButtons.Length; index++ )
        {
            if ( PanPart( index ).Contains( point ) )
            {
                return index;
            }
        }

        return null;
    }

    private bool CanPressPan( Point2 point ) => PanAt( point ) is { } index && _pan.CanMove( PanButtons[index].Direction );

    private Outcome? HandlePan( InputEvent input )
    {
        switch ( input )
        {
            case Tick tick:
                return _pan.Tick( tick.Timestamp );
            case InteractionCanceled or FocusChanged { Gained: false }:
                _pressed = null;

                return _pan.Stop( );
            case PointerLeft:
                _pan.Hover( null );

                return null;
            case PointerMoved moved:
                var hover = PanAt( moved.Position );
                _pan.Hover( hover is { } part ? PanButtons[part].Direction : null );

                return null;
            case PointerButton { Button: MouseButton.Left } button:
                _pan.Hover( null );
                if ( !button.Pressed && PanButtons.Any( item => item.Key == _pressed ) )
                {
                    _pressed = null;
                    _pan.Release( );

                    return Outcome.Consumed;
                }

                if ( button.Pressed && PanAt( button.Position ) is { } index )
                {
                    var pan = PanButtons[index];
                    if ( !_pan.CanMove( pan.Direction ) )
                    {
                        return Outcome.Consumed;
                    }

                    _pressed = pan.Key;

                    return _pan.Press( pan.Direction );
                }

                return null;
            default:
                return null;
        }
    }

    private IEnumerable<DisplayNode> PanNodes( )
    {
        for ( var index = 0; PanShown && index < PanButtons.Length; index++ )
        {
            var pan = PanButtons[index];
            var enabled = _pan.CanMove( pan.Direction );
            var visual = new WidgetVisual( WidgetKind.Button, pan.Arrow, enabled, Pressed: _pressed == pan.Key )
            {
                Centered = true,
                HelpStyle = StyleFor( enabled ),
                AccessibleName = app.UiText.Zoom.Moves[pan.Direction]
            };

            yield return new( new( NodeLayer.Overlay, pan.Key, 0 ), PanPart( index ), NodeSpace.Screen, visual );
        }
    }

    private void BuildPanTooltip( DisplayListBuilder builder )
    {
        if ( !PanShown || !Pill || _pan.Tooltip is not { } tooltip )
        {
            return;
        }

        for ( var index = 0; index < PanButtons.Length; index++ )
        {
            if ( PanButtons[index].Direction == tooltip.Direction )
            {
                _pan.BuildTooltip( builder, PanPart( index ) );

                return;
            }
        }
    }

    public long? NextDeadline( long now ) => _pan.Deadline;
}

file static class LocalNames
{
    internal const string ZoomPill = ZoomPillNames.Surface;

    internal const string ZoomPillFrozen = "zoom-pill:frozen";

    internal const string ZoomPillFrozenLabel = "zoom-pill:frozen-label";

    internal const string ZoomPillIn = "zoom-pill:in";

    internal const string ZoomPillLive = "zoom-pill:live";

    internal const string ZoomPillOut = "zoom-pill:out";

    internal const string ZoomPillReset = "zoom-pill:reset";

    internal const string ZoomPillValue = "zoom-pill:value";
}
