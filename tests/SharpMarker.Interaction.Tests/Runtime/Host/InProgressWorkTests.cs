using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// What each entry point that ends work in progress leaves behind, for each kind of work it can find: a colour previewed on typed text or on
/// a selection, a freeform polygon draft, a stroke being drawn and an image crop. Each row names what is still going on afterwards, and
/// whether a previewed colour was committed; an empty row means everything ended and nothing previewed was kept. A command that command
/// availability refuses while the work goes on leaves it going.
/// </summary>
public sealed class InProgressWorkTests
{
    public static TheoryData<string, string, string> EndStates => new( )
    {
        { Hide, TypedPreview, TextKept },
        { Hide, SelectionPreview, Nothing },
        { Hide, PolygonDraft, Nothing },
        { Hide, HeldStroke, Nothing },
        { Hide, Crop, Nothing },
        { MonitorMove, TypedPreview, TextKept },
        { MonitorMove, SelectionPreview, Nothing },
        { MonitorMove, PolygonDraft, Nothing },
        { MonitorMove, HeldStroke, Nothing },
        { MonitorMove, Crop, Nothing },
        { ToolbarMove, TypedPreview, TextKept },
        { ToolbarMove, SelectionPreview, Nothing },
        { ToolbarMove, PolygonDraft, Nothing },
        { ToolbarMove, HeldStroke, Nothing },
        { ToolbarMove, Crop, Nothing },
        { Shutdown, TypedPreview, TextKept },
        { Shutdown, SelectionPreview, Nothing },
        { Shutdown, PolygonDraft, Draft },
        { Shutdown, HeldStroke, Nothing },
        { Shutdown, Crop, Nothing },
        { PageShown, TypedPreview, TextKept },
        { PageShown, SelectionPreview, Nothing },
        { PageShown, PolygonDraft, Nothing },
        { PageShown, HeldStroke, Nothing },
        { PageShown, Crop, Nothing },
        { PresenterLock, TypedPreview, TextKept },
        { PresenterLock, SelectionPreview, Nothing },
        { PresenterLock, PolygonDraft, Nothing },
        { PresenterLock, HeldStroke, Nothing },
        { PresenterLock, Crop, Nothing },
        { ToolChosen, TypedPreview, Refused },
        { ToolChosen, SelectionPreview, Nothing },
        { ToolChosen, PolygonDraft, Nothing },
        { ToolChosen, HeldStroke, Nothing },
        { ToolChosen, Crop, Nothing },
        { Passthrough, TypedPreview, "preview, typing" },
        { Passthrough, SelectionPreview, Nothing },
        { Passthrough, PolygonDraft, Draft },
        { Passthrough, HeldStroke, "preview, captured" },
        { Passthrough, Crop, StillCropping },
        { Laser, TypedPreview, Refused },
        { Laser, SelectionPreview, Nothing },
        { Laser, PolygonDraft, Draft },
        { Laser, HeldStroke, Nothing },
        { Laser, Crop, StillCropping },
        { Whiteboard, TypedPreview, Refused },
        { Whiteboard, SelectionPreview, Nothing },
        { Whiteboard, PolygonDraft, Nothing },
        { Whiteboard, HeldStroke, Nothing },
        { Whiteboard, Crop, Nothing }
    };

    [Theory]
    [MemberData( nameof( EndStates ) )]
    public void EachEntryPointLeavesEachWorkInProgressAsTheTableSays( string entry, string work, string expected )
    {
        var s = Scenario.Start( session: work == Crop ? ImageEditingTests.ImageSession( ) : null );
        var first = s.App.ActivePage;
        s.Command( CommandNames.NewScene );

        var second = s.App.ActivePage;
        s.App.ShowPage( first );
        if ( entry == PresenterLock )
        {
            s
                .Command( CommandNames.TogglePresenterMode )
                .Command( CommandNames.ToggleLaserPointer )
                .Command( CommandNames.ToggleLaserPointer );
        }

        var edit = Begin( s, work );

        Run( s, entry, second );

        Assert.Equal( expected, EndState( s, edit ) );
    }

    private static readonly Rgba Previewed = new( 20, 140, 60 );

    private static StyleEditSession? Begin( Scenario s, string work )
    {
        switch ( work )
        {
            case TypedPreview:
                s
                    .Command( CommandNames.EnterTextMode )
                    .Press( 200, 200 )
                    .Release( )
                    .Text( "hello" );

                return Previewing( s, StyleTarget.TypedText );
            case SelectionPreview:
                s
                    .Command( CommandNames.EnterRectangleMode )
                    .Press( 600, 200 )
                    .Move( 700, 300 )
                    .Release( )
                    .Command( CommandNames.EnterSelectMode )
                    .Command( CommandNames.SelectAllObjects );

                return Previewing( s, StyleTarget.Selection );
            case PolygonDraft:
                s
                    .Command( CommandNames.EnterFreeformPolygonMode )
                    .Press( 700, 500 )
                    .Release( )
                    .Advance( 500 )
                    .Press( 850, 500 )
                    .Release( );

                return null;
            case HeldStroke:
                s
                    .Command( CommandNames.EnterPenMode )
                    .Press( 100, 600 )
                    .Move( 200, 650 );

                return null;
            default:
                s
                    .Command( CommandNames.EnterSelectMode )
                    .Command( CommandNames.SelectAllObjects )
                    .Command( CommandNames.CropImage );

                return null;
        }
    }

    private static StyleEditSession Previewing( Scenario s, StyleTarget target )
    {
        var edit = s.App.BeginStyleEdit( )!;
        Assert.Equal( target, edit.Target );
        Assert.True( edit.Preview( "stroke", new PropertyValue.Color( Previewed ) ) );

        return edit;
    }

    private static void Run( Scenario s, string entry, SceneId second )
    {
        switch ( entry )
        {
            case Hide:
                s.App.Suspend( );

                break;
            case MonitorMove:
                s.App.PrepareOutputMove( );

                break;
            case ToolbarMove:
                s.App.PrepareToolbarMove( );

                break;
            case Shutdown:
                s.App.PrepareShutdown( );

                break;
            case PageShown:
                s.App.ShowPage( second );

                break;
            case PresenterLock:
                s.App.ApplyConfiguration( s.App.State.Config with
                {
                    Overlay = s.App.State.Config.Overlay with { PresenterToolBehavior = PresenterToolBehavior.LaserLocked }
                } );

                break;
            case ToolChosen:
                s.Command( CommandNames.EnterHighlighterMode );

                break;
            case Passthrough:
                s.Command( CommandNames.TogglePassthrough );

                break;
            case Laser:
                s.Command( CommandNames.ToggleLaserPointer );

                break;
            default:
                s.Command( CommandNames.ToggleWhiteboard );

                break;
        }
    }

    /// <summary>What is still going on, and whether a previewed colour reached the document, in a fixed order.</summary>
    private static string EndState( Scenario s, StyleEditSession? edit )
    {
        var facts = new List<string>( );
        AddIf( facts, edit?.IsActive == true, "style edit" );
        AddIf( facts, s.App.State.HasPreview, "preview" );
        AddIf( facts, s.Surfaces.Contains( TestSurfaceNames.Text ), "typing" );
        AddIf( facts, s.Surfaces.Contains( CropSurface ), "cropping" );
        AddIf( facts, s.App.Router.Captured is not null, "captured" );
        AddIf( facts, s.App.Build( ).Any( node => node.Key.Owner == DraftNode ), "draft" );

        var shapes = s.Session.Document.Scenes.SelectMany( scene => scene.Shapes ).ToArray( );
        AddIf( facts, shapes.Any( shape => shape is TextShape { Text: "hello" } ), "text kept" );
        AddIf( facts, shapes.Any( shape => shape.Style.Stroke == Previewed ), "previewed colour kept" );

        return string.Join( ", ", facts );
    }

    private static void AddIf( List<string> facts, bool condition, string fact )
    {
        if ( condition )
        {
            facts.Add( fact );
        }
    }

    private const string CropSurface = "image-crop";

    private const string DraftNode = "polygon-draft";

    private const string Nothing = "";

    private const string TextKept = "text kept";

    private const string Draft = "draft";

    /// <summary>A command refused while a colour is previewed on the text being typed leaves both going.</summary>
    private const string Refused = "style edit, preview, typing";

    private const string StillCropping = "preview, cropping";

    private const string TypedPreview = "a colour previewed on typed text";

    private const string SelectionPreview = "a colour previewed on a selection";

    private const string PolygonDraft = "a freeform polygon draft";

    private const string HeldStroke = "a stroke being drawn";

    private const string Crop = "an image crop";

    private const string Hide = "hide";

    private const string MonitorMove = "a move to another monitor";

    private const string ToolbarMove = "the toolbar's move to another monitor";

    private const string Shutdown = "shutdown";

    private const string PageShown = "another page shown";

    private const string PresenterLock = "Presenter mode's Laser locked by a reload";

    private const string ToolChosen = "another tool chosen";

    private const string Passthrough = "passthrough";

    private const string Laser = "the Laser";

    private const string Whiteboard = "the whiteboard";
}
