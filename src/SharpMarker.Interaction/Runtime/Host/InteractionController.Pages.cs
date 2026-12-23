using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Pages per monitor: each monitor taking part is a named view that may keep a page of its own. The monitor with the toolbar always
/// shows the active page, so editing, undo and page navigation work as on one monitor; the others show their own pages as they are.
/// </summary>
public sealed partial class InteractionController
{
    private readonly QuietStatusLine _quietStatus = new( );

    /// <summary>The page the document shows and edits now.</summary>
    public SceneId ActivePage => State.Scene.Id;

    /// <summary>
    /// The quiet status line of a monitor without the toolbar: the monitor, the board and page it shows, the one it keeps or the active
    /// one, and whether it passes input through; none while the status bar is hidden.
    /// </summary>
    public DisplayNode? QuietStatus( string monitor, SceneId? page, bool passesThrough, Size2 size ) =>
        _quietStatus.Build( State, monitor, page, passesThrough, size, UiText );

    /// <summary>The page a view keeps, or none when it keeps none or its page is gone; such a view shows the active page.</summary>
    public SceneId? ViewPage( string view ) =>
        State.Session.ViewPages.TryGetValue( view, out var page ) && State.Session.Document.Scenes.Any( scene => scene.Id == page ) ? page : null;

    /// <summary>A view now shows <paramref name="page"/>; the session keeps it with the drawing, outside the history.</summary>
    [SettlesNothing( "It publishes only which page a monitor keeps; the page shown here stays." )]
    public void BindView( string view, SceneId page )
    {
        if ( State.Session.ViewPages.TryGetValue( view, out var bound ) && bound == page )
        {
            return;
        }

        _runtime.Publisher.Publish( State.Session with { ViewPages = State.Session.ViewPages.SetItem( view, page ) } );
    }

    /// <summary>
    /// Makes a page the active one, as choosing it in the boards panel does; the toolbar has moved to the monitor that already shows it, so
    /// no page transition plays over it, and a freeze of every monitor goes with the toolbar.
    /// </summary>
    public Outcome ShowPage( SceneId page ) => _runtime.SettleAfterChange( _runtime.Scenes.SwitchScene( page, toolbarArrives: true ) );

    /// <summary>Whether a page's board covers its monitor completely, so the compositor need not draw what is beneath it.</summary>
    public bool IsPageOpaque( SceneId page ) => State.Session.Document.BackdropOf( Page( page ) ).Board is { A: 255 };

    /// <summary>Whether a monitor showing a page, or the active one when none, shows the live desktop, which passthrough can hand input to.</summary>
    public bool ShowsLiveDesktop( SceneId? page ) =>
        page is { } kept ? State.Session.Document.BackdropOf( Page( kept ) ).IsLive : State.ShownBackdrop.IsLive;

    /// <summary>Where a page shows, as its board offset when its board may move, so another monitor shows it where the toolbar's would.</summary>
    public Vector2 PageOffset( SceneId page ) =>
        State.Config.Boards.PanEnabled && State.Session.Document.BackdropOf( Page( page ) ).Board is not null
            ? State.Session.PageOffsets.GetValueOrDefault( page )
            : default;

    /// <summary>
    /// What another monitor shows of a page that is not the active one: its board over the whole surface and its drawing, nothing live.
    /// Each page shown keeps its own nodes, so monitors that keep different pages do not build each other's again every frame, and a change
    /// to a page makes nodes only for what changed: a new size or board a new background, new shapes their own nodes.
    /// </summary>
    public ImmutableArray<DisplayNode> PageNodes( SceneId page, Size2 size )
    {
        var scene = Page( page );
        if ( !_pages.TryGetValue( page, out var shown ) )
        {
            ForgetUnboundPages( );
            shown = new( );
            _pages.Add( page, shown );
        }

        return shown.For( scene, State.Session.Document.BackdropOf( scene ), size, State.Kinds, State.ShapeContext );
    }

    private Scene Page( SceneId page )
    {
        foreach ( var scene in State.Session.Document.Scenes )
        {
            if ( scene.Id == page )
            {
                return scene;
            }
        }

        throw new InvalidOperationException( "The page is not in the document." );
    }

    private bool HoldsPage( SceneId page )
    {
        foreach ( var scene in State.Session.Document.Scenes )
        {
            if ( scene.Id == page )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The pages other monitors show, each with its nodes.</summary>
    private readonly Dictionary<SceneId, ShownPage> _pages = [];

    private readonly List<SceneId> _unbound = [];

    /// <summary>The session the cached pages were last checked against.</summary>
    private Session? _pagesSession;

    /// <summary>
    /// Once the session has changed, as with every edit, a view unbound or another session opened, the pages no view keeps or the document no
    /// longer holds leave, so a monitor that stopped showing a page does not keep it alive. A frame of the same session checks nothing.
    /// </summary>
    private void ForgetStalePages( )
    {
        if ( ReferenceEquals( _pagesSession, State.Session ) )
        {
            return;
        }

        _pagesSession = State.Session;
        if ( _pages.Count > 0 )
        {
            ForgetUnboundPages( );
        }
    }

    /// <summary>Before a page joins, the pages no view keeps any more, or the document no longer holds, leave.</summary>
    private void ForgetUnboundPages( )
    {
        foreach ( var page in _pages.Keys )
        {
            if ( !IsBound( page ) || !HoldsPage( page ) )
            {
                _unbound.Add( page );
            }
        }

        foreach ( var page in _unbound )
        {
            _pages.Remove( page );
        }

        _unbound.Clear( );
    }

    private bool IsBound( SceneId page )
    {
        foreach ( var (_, bound) in State.Session.ViewPages )
        {
            if ( bound == page )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One page as another monitor shows it, built again only in the parts that changed.</summary>
    private sealed class ShownPage
    {
        private readonly DocumentNodes _document = new( );

        private Scene? _scene;

        private Size2 _size;

        private Backdrop? _backdrop;

        private DisplayNode? _drawing;

        private ImmutableArray<DisplayNode> _nodes = [];

        internal ImmutableArray<DisplayNode> For( Scene scene, Backdrop backdrop, Size2 size, ShapeKindRegistry kinds, ShapeContext context )
        {
            if ( ReferenceEquals( scene, _scene ) && _size == size && backdrop == _backdrop )
            {
                return _nodes;
            }

            _scene = scene;
            _size = size;
            _backdrop = backdrop;
            var background = new DisplayNode( new( NodeLayer.Background, NodeOwners.Scene, 0 ), new( 0, 0, size.Width, size.Height ), NodeSpace.Screen,
                backdrop );

            var drawing = _document.For( scene.Shapes, kinds, context );
            if ( drawing.IsEmpty )
            {
                _drawing = null;
                _nodes = [background];

                return _nodes;
            }

            if ( _drawing?.Payload is not DocumentVisual { } kept || kept.Nodes != drawing )
            {
                _drawing = new( new( NodeLayer.Document, NodeOwners.Document, 0 ), default, NodeSpace.World, new DocumentVisual( drawing, null ) );
            }

            _nodes = [background, _drawing];

            return _nodes;
        }
    }
}
