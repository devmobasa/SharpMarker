using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// A page per monitor. The monitor with the toolbar shows the active page and keeps it as its own; the others show the pages they keep,
/// so one can show a whiteboard while another shows the live desktop. When the toolbar moves to a monitor, its page becomes the active
/// one. A stroke never crosses onto a monitor that shows another page, and a press there moves the toolbar first.
/// </summary>
public sealed partial class MonitorPolicy<THost>
{
    /// <summary>The step, in logical pixels, at which a move is checked against monitors that show another page.</summary>
    private const float PageEdgeStep = 4;

    /// <summary>How often the edge between two samples is halved: a step of 4 pixels, to within a sixty-fourth of a pixel.</summary>
    private const int EdgeRounds = 8;

    /// <summary>The page last kept for the toolbar's monitor; a different one kept there now came with a session loaded since.</summary>
    private (string Role, SceneId Page)? _keptPage;

    /// <summary>Across several monitors, each monitor keeps a page of its own.</summary>
    private bool PagePerMonitor => AcrossShowing && pagePerMonitor?.Invoke( ) == true;

    /// <summary>The page another monitor keeps when it is not the active one; null when it shows the active page.</summary>
    public SceneId? OwnPageOf( THost host )
    {
        if ( !PagePerMonitor || RoleOf( host ) is not { } role || controller.ViewPage( role ) is not { } page )
        {
            return null;
        }

        return page == controller.ActivePage ? null : page;
    }

    /// <summary>
    /// The toolbar's monitor keeps the active page as its own, so it shows it again when the toolbar comes back. A session loaded during the
    /// showing first shows the page that monitor keeps in it, rather than overwriting it.
    /// </summary>
    public void KeepActivePage( )
    {
        if ( !PagePerMonitor || RoleOf( Toolbar ) is not { } role )
        {
            return;
        }

        if ( IsKeptPageReplaced( role ) )
        {
            ShowOwnPage( Toolbar );
        }

        controller.BindView( role, controller.ActivePage );
        _keptPage = (role, controller.ActivePage);
    }

    /// <summary>Whether another monitor's board covers it completely: its own page's board, or the active page's.</summary>
    public bool IsOpaque( THost host ) => OwnPageOf( host ) is { } page ? controller.IsPageOpaque( page ) : controller.IsOpaque;

    /// <summary>The toolbar arrives at a monitor that keeps another page: that page becomes the active one.</summary>
    public void ShowOwnPage( THost host )
    {
        if ( OwnPageOf( host ) is { } page )
        {
            owner.Perform( controller.ShowPage( page ) );
        }
    }

    /// <summary>
    /// Whether a press on another monitor, <paramref name="host"/>, may act now: it shows the active page and the press draws there. Where
    /// the toolbar stays it may draw while the toolbar's monitor passes input through, which that monitor keeps doing.
    /// </summary>
    public bool MayPressOn( THost? host, MouseButton button, bool toolbarStays ) =>
        ShowsActivePage( host ) && controller.PressActsAcrossMonitors( button, toolbarStays );

    /// <summary>
    /// Where a move in the toolbar monitor's space reaches another monitor that shows another page, where a held stroke ends: the last point
    /// before that monitor, or none when the move never reaches one. The whole move is checked, so a fast one cannot jump across such a
    /// monitor, and the stroke is drawn up to the edge however few samples the move had.
    /// </summary>
    public Point2? PageEdgeOn( Point2 from, Point2 to )
    {
        if ( !PagePerMonitor )
        {
            return null;
        }

        var length = MathF.Sqrt( (to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y) );
        var steps = Math.Max( 1, ( int ) MathF.Ceiling( length / PageEdgeStep ) );
        var before = from;
        for ( var step = 1; step <= steps; step++ )
        {
            var along = step / ( float ) steps;
            var point = new Point2( from.X + (to.X - from.X) * along, from.Y + (to.Y - from.Y) * along );
            if ( IsOnAnotherPage( point ) )
            {
                return EdgeBetween( before, point );
            }

            before = point;
        }

        return null;
    }

    /// <summary>The page kept for the toolbar's monitor is not the one last kept there, so a session loaded since brought it.</summary>
    private bool IsKeptPageReplaced( string role ) =>
        _keptPage is { } kept && kept.Role == role && controller.ViewPage( role ) is { } stored && stored != kept.Page;

    /// <summary>Narrows the edge between a point on the page and one past it to a small fraction of a pixel, keeping to the page's side.</summary>
    private Point2 EdgeBetween( Point2 inside, Point2 beyond )
    {
        for ( var round = 0; round < EdgeRounds; round++ )
        {
            var middle = new Point2( (inside.X + beyond.X) / 2, (inside.Y + beyond.Y) / 2 );
            if ( IsOnAnotherPage( middle ) )
            {
                beyond = middle;
            }
            else
            {
                inside = middle;
            }
        }

        return inside;
    }

    private bool IsOnAnotherPage( Point2 point )
    {
        foreach ( var host in _others )
        {
            var place = PlaceOf( host );
            var size = host.Size;
            var area = new Rect2( place.X, place.Y, place.X + size.Width, place.Y + size.Height );
            if ( area.Contains( point ) && OwnPageOf( host ) is not null )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a host shows the active page, so a stroke may start on it at once.</summary>
    private bool ShowsActivePage( THost? host ) => host is not null && OwnPageOf( host ) is null;
}
