using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// A persistent board/page chip in a configured corner, clear of the chrome. Left clicks pass through; right-click opens quick options.
/// While the zoom pill is hidden
/// and the status line with it, it leads with the zoom, so that a narrow badge cut short keeps it, or shows the zoom alone, as Wayscriber's
/// corner badge does.
/// </summary>
internal sealed class BoardBadgeSurface( IBoardBadgeContext app ) : IDodging
{
    internal const string Name = "board-badge";

    private const float Height = 26;

    private static readonly TextStyle Font = new( FontNames.Sans, 13 );

    private Document? _document;

    private string? _language;

    private bool _board;

    private bool _hints;

    private bool _unread;

    private (float Zoom, bool Locked)? _zoom;

    private ChipVisual _visual = new( "", 1 );

    private float _width;

    private DisplayNode? _node;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.Chrome;

    public int StackOrder => 20;

    public bool WantsKeys => false;

    private Vector2 _shift;

    public Rect2? Resting => Place( );

    public IReadOnlyList<Rect2> Avoid => app.FloatingObstacles;

    public Vector2 Shift => Resting is { } bounds ? Clear( bounds ) ?? default : default;

    public void Dodged( Vector2 shift ) => _shift = shift;

    public bool Contains( Point2 point ) => false;

    private bool IsMenuTarget( Point2 point ) => Place( ) is { } bounds && Clear( bounds ) is not null && bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button == MouseButton.Right && IsMenuTarget( point ) ? Claim.Consume : Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is PointerButton { Button: MouseButton.Right, Pressed: true } press && IsMenuTarget( press.Position ) && Place( ) is { } bounds )
        {
            return app.OpenStatusMenu( ChromeMenuNames.Badge, bounds.Translate( Shift ) );
        }

        return Outcome.Ignored;
    }

    public long? NextDeadline( long now ) => null;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( Place( ) is not { } bounds || Clear( bounds ) is null )
        {
            _document = null;

            return;
        }

        if ( app.BoardHints )
        {
            bounds = new( bounds.Left + BoardSlotHints.Width, bounds.Top, bounds.Right, bounds.Bottom );
        }

        if ( _node is null || _node.Bounds != bounds || !ReferenceEquals( _node.Payload, _visual ) )
        {
            _node = new( new( NodeLayer.Overlay, Id.Value, 0 ), bounds, NodeSpace.Screen, _visual );
        }

        builder.Add( _node );
        if ( app.BoardHints )
        {
            var chip = new Rect2( bounds.Left - BoardSlotHints.Width, bounds.Top, bounds.Left, bounds.Bottom );
            BoardSlotHints.Add( builder, app.Session.Document, app.Session.Document.ActiveBoard.Id, chip, NodeLayer.Overlay, BoardSlotHints.Badge );
        }
    }

    private Vector2? Clear( Rect2 bounds ) => PanelPlacement.Clear( bounds, PanelPlacement.ClearToolbar( bounds, _shift, app.DrawnToolbarBounds ), Avoid,
        app.Size, _shift != default );

    private Rect2? Place( )
    {
        if ( !app.CornerBadgeShown )
        {
            _document = null;

            return null;
        }

        // Keep a stable home while the toolbar slides; the shared dodge and drawn-toolbar clearance move the badge from there.
        var free = app.FreeArea;
        if ( free.Height < Height || free.Width < 48 )
        {
            _document = null;

            return null;
        }

        Refresh( );
        var width = MathF.Min( _width, free.Width );
        var corner = app.FloatingBadgePosition;
        var left = corner is BadgePosition.TopRight or BadgePosition.BottomRight ? free.Right - width : free.Left;
        var top = corner is BadgePosition.BottomLeft or BadgePosition.BottomRight ? free.Bottom - Height : free.Top;
        var home = new Rect2( left, top, left + width, top + Height );
        var placement = PanelPlacement.Clear( home, default, app.RestingObstacles, app.Size, false ) ??
                        PanelPlacement.Clear( home, default, Avoid, app.Size, false );

        if ( placement is not { } shift )
        {
            _document = null;

            return null;
        }

        return home.Translate( shift );
    }

    /// <summary>Whether the badge already shows this document, board, zoom, language, slot hints and unread dot.</summary>
    private bool IsUnchanged( Document document, bool showsBoard, (float Zoom, bool Locked)? zoom ) =>
        ReferenceEquals( _document, document ) && _board == showsBoard && _zoom == zoom && _language == app.UiText.Language &&
        _hints == app.BoardHints && _unread == (app.Activity.UnreadCount > 0);

    private void Refresh( )
    {
        var document = app.Session.Document;
        var showsBoard = app.FloatingBadgeShown;
        (float Zoom, bool Locked)? zoom = app.ZoomInBadge ? (app.Zoom, app.ZoomLocked) : null;
        if ( IsUnchanged( document, showsBoard, zoom ) )
        {
            return;
        }

        _document = document;
        _language = app.UiText.Language;
        _board = showsBoard;
        _hints = app.BoardHints;
        _unread = app.Activity.UnreadCount > 0;
        _zoom = zoom;
        var readout = zoom is { } shown ? ZoomPillSurface.Readout( shown.Zoom, shown.Locked, app.UiText.Zoom ) : null;
        var label = !showsBoard ? readout ?? "" : (readout is null ? "" : readout + " | ") + BoardLabel( document );
        label += _unread ? " ●" : "";
        _visual = new( label, 1 );
        _width = MathF.Ceiling( app.TextLayout.Layout( label, Font, null, app.UiText.Language )
                     .Size.Width ) +
                 16 + (_hints ? BoardSlotHints.Width : 0);
    }

    private string BoardLabel( Document document )
    {
        var board = document.ActiveBoard;
        var name = TextEdit.Truncate( board.Name, 20 );
        if ( name != board.Name )
        {
            name += "…";
        }

        var (page, pages) = document.PagePlace( document.Active );
        var index = document
            .ListedBoards( )
            .ToList( )
            .IndexOf( board );

        return app.UiText.Boards.Badge( index + 1, document.Boards.Length, name, page + 1, pages );
    }
}
