using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// The status line, a pill in a configured corner whose segments work like the chips of wayscriber's status bar: the
/// scene opens the scene list, the board the background menu, the colour dot the colour picker, and the tool and its size the radial
/// menu; Moved puts a moved board back, a colour profile's segment shows the drawing in its own colours again, and Click highlights,
/// Toolbar hidden and Help do what they name. A segment highlights under the pointer, explains itself in a tooltip and acts on release over
/// the segment it was pressed on. A notice leads the line and only reads; a notice shown
/// without the status line takes no clicks. Right-click opens quick options; other buttons and the wheel reach the canvas below.
/// A display-only pill passes left clicks through and has no hover or tooltip; right-click still opens its quick options.
/// </summary>
internal sealed partial class StatusBarSurface( IStatusBarContext app ) : IDodging
{
    /// <summary>The text starts this far inside the pill and ends this far before its right edge.</summary>
    private float Inset => _layoutStyle?.Padding ?? StatusBarNames.DefaultPadding;

    private float DotWidth => 2 * (_layoutStyle?.DotRadius ?? StatusBarNames.DefaultDotRadius);

    /// <summary>The plain bullet, shown when the tool has no colour to pick.</summary>
    private const float BulletWidth = 6;

    private const float DotGap = 6;

    private static readonly TextStyle TooltipFont = new( FontNames.Sans, 12 );

    private readonly TooltipState _tooltip = new( app.Clock );

    private StatusAction? _hover;

    private StatusAction? _pressed;

    /// <summary>What the status was laid out for: its text, the room, the chrome revision for its options and language, and its obstacles.</summary>
    private (StatusVisual? Status, Size2 Size, float End, long Chrome, Rect2? Toolbar, Rect2? Band) _laidOut;

    private StatusVisual? _placed;

    private (StatusVisual? Placed, StatusAction? Hover, StatusAction? Pressed) _built;

    private DisplayNode? _node;

    private StatusVisual? _layoutStyle;

    public SurfaceId Id { get; } = new( SurfaceNames.StatusBar );

    public SurfaceTraits Traits => SurfaceTraits.Chrome | SurfaceTraits.Permanent;

    /// <summary>Under the zoom pill, which never overlaps it, and under every panel and popup.</summary>
    public int StackOrder => 18;

    public bool WantsKeys => false;

    private Rect2 Bounds { get; set; }

    private bool Interactive => app.StatusBarOptions.StatusBarInteractive && app.StatusVisible ||
                                app.WaitingMessages > 0;

    public bool Contains( Point2 point ) => Interactive && Placed( ) is not null && Bounds.Contains( point ) && IsInteractiveAt( point );

    private bool IsInteractiveAt( Point2 point ) => app.StatusBarOptions.StatusBarInteractive && app.StatusVisible ||
                                                   PartFor( StatusAction.WaitingMessages )?.Hit.Contains( point ) == true;

    public Rect2? Resting => (app.StatusVisible || app.WaitingMessages > 0) && Placed( ) is not null ? Bounds : null;

    /// <summary>The visible pill, including a notice shown while the status line itself is hidden.</summary>
    internal Rect2? LayoutBounds => Placed( ) is not null ? Bounds : null;

    /// <summary>Whether the segment survived layout and can be clicked, using the same placement as painting and hit testing.</summary>
    internal bool Shows( StatusAction action ) => app.StatusVisible && app.StatusBarOptions.StatusBarInteractive &&
        Placed( ) is { } placed && placed.Parts.Any( part => part.Segment.Action == action );

    /// <summary>How far the chrome is drawn and hit from where it rests while it slides aside from a stroke.</summary>
    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    private readonly List<Rect2> _obstacles = [];

    public IReadOnlyList<Rect2> Avoid => app.PillObstacles( this, _obstacles );

    private bool IsMenuTarget( Point2 point ) => app.StatusVisible && Placed( ) is not null && Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button )
    {
        if ( button == MouseButton.Right && IsMenuTarget( point ) )
        {
            return Claim.Consume;
        }

        if ( button != MouseButton.Left || !Contains( point ) )
        {
            return Claim.None;
        }

        return PartAt( point ) is not null ? Claim.Capture : Claim.Consume;
    }

    public string Cursor( Point2 point ) => Contains( point ) && PartAt( point ) is not null ? "pointer" : "default";

    public Outcome Handle( InputEvent input )
    {
        switch ( input )
        {
            case Tick tick:
                _tooltip.Tick( tick.Timestamp );

                return Outcome.Ignored;
            case InteractionCanceled or FocusChanged { Gained: false }:
                _pressed = null;
                _tooltip.Click( );

                return Outcome.Ignored;
            case PointerLeft:
                _hover = null;
                _tooltip.Hover( null, null );

                return Outcome.Ignored;
            case PointerMoved moved:
                var hovered = Contains( moved.Position ) ? PartAt( moved.Position ) : null;
                _hover = hovered?.Segment.Action;
                _tooltip.Hover( _hover?.ToString( ), hovered?.Segment.Tooltip );

                return Outcome.Consumed;
            case PointerButton { Button: MouseButton.Left } button:
                return Press( button );
            case PointerButton { Button: MouseButton.Right, Pressed: true } button when IsMenuTarget( button.Position ):
                _tooltip.Click( );

                return app.OpenStatusMenu( StatusBarNames.Pane, Bounds.Translate( Shift ) );
            default:
                return Outcome.Ignored;
        }
    }

    private Outcome Press( PointerButton button )
    {
        if ( !Interactive )
        {
            _pressed = null;

            return Outcome.Ignored;
        }

        _tooltip.Click( );
        var hit = PartAt( button.Position );
        if ( button.Pressed )
        {
            _pressed = hit?.Segment.Action;

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = null;

        return hit is not null && hit.Segment.Action == pressed ? Activate( hit ) : Outcome.Consumed;
    }

    private Outcome Activate( StatusPart part ) => part.Segment.Action switch
    {
        StatusAction.Scenes => app.Execute( CommandNames.ToggleSceneList ),

        // Menus open at the segment where it shows, aside from a stroke or not.
        StatusAction.Background => app.OpenStatusMenu( Names.TokenNames.Background, part.Hit.Translate( Shift ) ),
        StatusAction.Color => app.OpenColorPicker( part.Hit.Translate( Shift ) ),
        StatusAction.SpotlightMagnification => app.OpenStatusMenu( "style", part.Hit.Translate( Shift ) ),

        // As Wayscriber's, the tool and its size open the radial menu at the segment.
        StatusAction.Tools or StatusAction.Style => app.OpenRadialMenu( part.Hit.Translate( Shift )
            .Center ),
        StatusAction.Board => app.Execute( CommandNames.ResetCanvasPosition ),
        StatusAction.Colors => app.Execute( CommandNames.ColorProfileNormal ),
        StatusAction.ClickHighlights => app.Execute( CommandNames.ToggleClickHighlights ),
        StatusAction.Toolbar => app.Execute( CommandNames.FocusToolbar ),
        StatusAction.Help => app.Execute( CommandNames.ToggleHelp ),
        StatusAction.Palette => app.Execute( CommandNames.OpenCommandPalette ),
        StatusAction.ActiveOutput => app.Execute( CommandNames.FocusNextOutput ),
        StatusAction.Activity => app.Execute( CommandNames.ShowActivity ),
        StatusAction.WaitingMessages => app.Execute( CommandNames.ShowWaitingMessages ),
        StatusAction.WhatsNew => app.Execute( CommandNames.OpenWhatsNew ),
        StatusAction.About => app.Execute( CommandNames.OpenAbout ),
        _ => Outcome.Consumed
    };

    /// <summary>The segment a click at this point acts on, if it acts at all.</summary>
    private StatusPart? PartAt( Point2 point ) => Placed( ) is { } placed
        ? placed.Parts.FirstOrDefault( part => part.Segment.Action != StatusAction.None && part.Hit.Contains( point ) )
        : null;

    /// <summary>The placed segment that acts as <paramref name="action"/> does; every frame asks, so it looks without a closure.</summary>
    private StatusPart? PartFor( StatusAction? action ) => action is { } wanted && _placed is { } placed && Index( placed, wanted ) is { } index
        ? placed.Parts[index]
        : null;

    /// <summary>
    /// The status laid out in its corner, clear of the toolbar and the zoom/delivery band. Cached until its inputs or obstacles change.
    /// </summary>
    private StatusVisual? Placed( )
    {
        if ( app.Status is not { } status || status is { Text.Length: 0, Notice: null } )
        {
            return null;
        }

        var size = app.Size;
        if ( size.Width <= 2 * Margin || size.Height <= 2 * Margin )
        {
            return null;
        }

        var bottom = app.StatusBarOptions.StatusBarPosition is BadgePosition.BottomLeft or BadgePosition.BottomRight;
        var band = app.StatusBandBounds;
        var shared = app.StatusBarOptions.StatusBarPosition == app.StatusBarOptions.ZoomPillPosition;
        var end = bottom && !shared && band is { } occupied ? occupied.Left - Margin : size.Width - Margin;
        if ( end < Margin + 2 * status.Padding + MinimumTextRoom )
        {
            end = size.Width - Margin;
        }

        var basis = (status, size, end, app.Revisions.Chrome, app.ToolbarBounds, band);

        if ( _placed is not null && _laidOut == basis )
        {
            return _placed.Parts.IsEmpty ? null : _placed;
        }

        _laidOut = basis;

        _placed = Layout( status, size, end );

        return _placed.Parts.IsEmpty ? null : _placed;
    }

    /// <summary>
    /// A pill made display-only, as its quick options or a reload make it, lets go of its hover, its press and its tooltip at the settle
    /// after the change, so a frame only draws it.
    /// </summary>
    public void Reflow( )
    {
        var hasInteraction = _hover is not null || _pressed is not null || _tooltip.Owner is not null;
        if ( !hasInteraction || app.StatusBarOptions.StatusBarInteractive || Placed( ) is null )
        {
            return;
        }

        var waiting = PartFor( StatusAction.WaitingMessages ) is not null;
        _hover = waiting && _hover == StatusAction.WaitingMessages ? _hover : null;
        _pressed = waiting && _pressed == StatusAction.WaitingMessages ? _pressed : null;
        _tooltip.Click( );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( Placed( ) is not { } placed )
        {
            return;
        }

        var interactive = Interactive;
        var hover = !interactive || PartFor( _hover ) is null ? null : _hover;
        var pressed = interactive ? _pressed : null;
        if ( _node is null || _built != (placed, hover, pressed) )
        {
            _built = (placed, hover, pressed);
            _node = new( new( NodeLayer.Chrome, LocalNames.Status, 0 ), Bounds, NodeSpace.Screen,
                placed with { Hovered = Index( placed, hover ), Pressed = Index( placed, pressed ) } );
        }

        builder.Add( _node );
        if ( interactive && _tooltip.Visible is { } tip && PartFor( _hover ) is { } part )
        {
            var tipSize = new Size2( MathF.Ceiling( app.TextLayout.Layout( tip, TooltipFont, null, app.UiText.Language )
                                         .Size.Width ) +
                                     24, 28 );

            builder.Add( new( new( NodeLayer.Overlay, LocalNames.StatusTooltip, 0 ), Popover.Anchor( part.Hit, tipSize, layout.Viewport ), NodeSpace.Screen,
                new WidgetVisual( WidgetKind.Tooltip, tip ) ) );
        }
    }

    private static int? Index( StatusVisual placed, StatusAction? action )
    {
        for ( var index = 0; action is not null && index < placed.Parts.Length; index++ )
        {
            if ( placed.Parts[index].Segment.Action == action )
            {
                return index;
            }
        }

        return null;
    }

    public long? NextDeadline( long now ) => _tooltip.NextDeadline;
}

/// <summary>What the status line uses.</summary>
internal interface IStatusBarContext : IPanelBasics, IPanelCommands, IChromeObstacles, IChromeMenus, IStatusChrome, IStateRevisions, IFontChoice
{
    /// <summary>The status line while it or a notice shows; none while the review screen shows its own.</summary>
    StatusVisual? Status { get; }

    int WaitingMessages { get; }
}

file static class LocalNames
{
    internal const string Status = "status";

    internal const string StatusTooltip = "status:tooltip";
}
