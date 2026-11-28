using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    [Fact]
    public void OpeningAnOverfullSessionKeepsEveryShapeEditableAndSavesEveryRemainingShape( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-limit-notice-" );
        try
        {
            var drawing = Scenario.StartCanvas( );
            drawing.Command( CommandNames.EnterRectangleMode );

            for ( var index = 0; index < 3; index++ )
            {
                drawing
                    .Press( 100 + index * 100, 200 )
                    .Move( 140 + index * 100, 240 )
                    .Release( );
            }

            var path = Path.Combine( root.FullName, "Target.wayscriber" );
            Write( path, drawing.Session );
            var bytes = File.ReadAllBytes( path );

            var active = Path.Combine( root.FullName, "Active.wayscriber" );
            using var source = new SessionStore( active );
            using var snapshot = source.Save( Session.Create( "Active" ), 0 ).Value!;
            var input = Input( root, SessionFileAction.Open, active, snapshot );
            input = input with
            {
                Request = input.Request with { Target = path },
                Policy = new( ) { MaximumShapesPerPage = 1 }
            };

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            Assert.True( delivered.Result.Success );
            var loaded = delivered.Result.Active!.Value;
            Assert.Equal( drawing.Session.Document.Active.Shapes, loaded.Session.Document.Active.Shapes );
            Assert.Equal( 3, loaded.Session.Histories[drawing.Session.Document.ActiveScene].Undo.Length );
            Assert.Equal( bytes, File.ReadAllBytes( path ) );

            var english = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );
            var chinese = SessionFailureText.FormatOperation( delivered, UiText.SimplifiedChinese, new SimplifiedChineseSessionFailureText( ) );
            Assert.Equal( UiText.English.AppNotices.SessionOpened, english );
            Assert.Equal( UiText.SimplifiedChinese.AppNotices.SessionOpened, chinese );

            var s = OpenOverfullSession( loaded.Session );
            Assert.Contains( "All drawings and history were kept", s.DisplayText( ), StringComparison.Ordinal );
            Assert.Equal( drawing.Session.Document.Active.Shapes, s.Scene.Shapes );
            Assert.Equal( 3, RenderedRectangles( s ) );
            EditOverfullPage( s, drawing.Session );

            using var store = new SessionStore( path, policy: input.Policy );
            var saved = store.Save( s.Session, loaded.Revision );
            using var written = saved.Value;
            Assert.Null( saved.Error );
            using var reloaded = store.Load( ).Value!;
            Assert.Equal( s.Scene.Shapes, reloaded.Session.Document.Active.Shapes );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static int RenderedRectangles( Scenario s ) => s.App
        .Build( )
        .SelectMany( node => node.Payload is DocumentVisual document ? document.Nodes : [node] )
        .Count( node => node.Payload is RectangleShape );

    private static void EditOverfullPage( Scenario s, Session original )
    {
        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 500, 200 )
            .Move( 540, 240 )
            .Release( );

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Contains( "Shape limit of 1 per page reached", s.DisplayText( ), StringComparison.Ordinal );

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 100, 220 )
            .Release( );

        Assert.Equal( original.Document.Active.Shapes[0].Id, s.App.State.Primary );

        s.Command( CommandNames.NudgeSelectionRight );
        Assert.NotEqual( original.Document.Active.Shapes[0].Placement, s.Scene.Shapes[0].Placement );

        s.Command( CommandNames.SetSelectionStrokeColor, new Rgba( 64, 156, 255 ) );
        Assert.NotEqual( original.Document.Active.Shapes[0].Style.Stroke, s.Scene.Shapes[0].Style.Stroke );

        s.Command( CommandNames.DeleteSelected );
        Assert.Equal( original.Document.Active.Shapes.Skip( 1 ), s.Scene.Shapes );

        s
            .Press( 200, 220 )
            .Release( );

        Assert.Equal( original.Document.Active.Shapes[1].Id, s.App.State.Primary );
        s.Command( CommandNames.DuplicateSelected );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Contains( "Shape limit of 1 per page reached", s.DisplayText( ), StringComparison.Ordinal );
    }

    private static Scenario OpenOverfullSession( Session session )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true, AtHome: false ) );
        s.Command( CommandNames.OpenSessionPanel );
        var home = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Default session" } ).Bounds.Center;

        s
            .Press( home.X, home.Y )
            .Release( );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        s.Complete( request, new SessionFileResolved( session, true, true, "Opened" ) );

        return s;
    }
}
