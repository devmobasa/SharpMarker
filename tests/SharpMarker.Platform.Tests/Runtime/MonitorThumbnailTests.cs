using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class MonitorThumbnailTests
{
    private const int Width = 800;

    private const int Height = 600;

    private static readonly Rgba FirstColor = new( 20, 200, 60 );

    private static readonly Rgba SecondColor = new( 220, 20, 60 );

    [Theory]
    [InlineData( Width, 0 )]
    [InlineData( -Width, 0 )]
    [InlineData( 0, Height )]
    [InlineData( 0, -Height )]
    public void ThePickerShowsBothMonitorPagesFromEitherMonitor( int x, int y )
    {
        var session = Pages( x, y );
        using var fixture = Open( session, x, y, separate: true );

        Assert.Equal( FirstColor, fixture.Runtime.ShownPixel( new( Width / 2, Height / 2 ) ) );
        Assert.Equal( session.Document.Scenes[1].Id, Assert.Single( fixture.Runtime.OtherMonitorViews ).Page );
        CheckPicker( fixture, session );

        fixture.Runtime.FocusOutput( true );
        fixture.Pump( );

        Assert.Equal( SecondColor, fixture.Runtime.ShownPixel( new( Width / 2, Height / 2 ) ) );
        CheckPicker( fixture, session );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void ASharedPagePreviewIncludesTheDrawingOnBothMonitors( )
    {
        var session = Pages( Width, 0 );
        var first = session.Document.Scenes[0];
        var second = session.Document.Scenes[1];
        session = session with
        {
            Document = session.Document with { Scenes = [first with { Shapes = first.Shapes.AddRange( second.Shapes ) }] },
            Histories = session.Histories.Remove( second.Id ),
            ViewPages = ImmutableDictionary<string, SceneId>.Empty
        };

        using var fixture = Open( session, Width, 0, separate: false );
        var picture = Assert.Single( OpenPicker( fixture ) ).Bounds;

        Assert.Equal( FirstColor, fixture.Runtime.ShownPixel( new( picture.Left + picture.Width / 4, picture.Top + picture.Height / 4 ) ) );
        Assert.Equal( SecondColor, fixture.Runtime.ShownPixel( new( picture.Right - picture.Width / 4, picture.Top + picture.Height / 4 ) ) );
        Assert.Null( fixture.Server.Failure );
    }

    private static RuntimeFixture Open( Session session, int x, int y, bool separate )
    {
        var fixture = new RuntimeFixture( session: session, size: new( Width, Height ), outputs:
        [
            new( 105, "wl_output", 4, new( "A", Width, Height, 0, 0, Width, Height ) ),
            new( 106, "wl_output", 4, new( "B", Width, Height, x, y, Width, Height ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: _ => new( [new( 105, "primary" ), new( 106, "secondary" )] ) );

        var controller = fixture.Controller;
        var config = controller.State.Config;
        controller.ApplyConfiguration( config with
        {
            Ui = config.Ui with { ReducedMotion = ReducedMotion.On },
            Toolbar = config.Toolbar with { Visible = false },
            Overlay = config.Overlay with { PagePerMonitor = separate }
        } );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        return fixture;
    }

    private static void CheckPicker( RuntimeFixture fixture, Session session )
    {
        var pictures = OpenPicker( fixture );
        foreach ( var (page, color) in new[] { (session.Document.Scenes[0], FirstColor), (session.Document.Scenes[1], SecondColor) } )
        {
            var picture = pictures.Single( node => (( SceneThumbnailVisual ) node.Payload).Scene.Id == page.Id );
            Assert.Equal( color, fixture.Runtime.ShownPixel( picture.Bounds.Center ) );
        }

        fixture.Controller.Execute( CommandNames.ToggleSceneList );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
    }

    private static DisplayNode[] OpenPicker( RuntimeFixture fixture )
    {
        fixture.Controller.Execute( CommandNames.ToggleSceneList );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        return fixture.Controller
            .Build( )
            .Where( node => node.Payload is SceneThumbnailVisual )
            .ToArray( );
    }

    private static Session Pages( int x, int y )
    {
        var session = Session.Create( );
        var first = session.Document.Scenes[0] with { Shapes = [Box( session, 0, 0, FirstColor )] };
        var second = Scene.Create( "Other monitor" ) with { Shapes = [Box( session, x, y, SecondColor )] };
        var pages = ImmutableDictionary<string, SceneId>.Empty
            .Add( "primary", first.Id )
            .Add( "secondary", second.Id );

        return session with
        {
            Document = session.Document with { Scenes = [first, second] },
            Histories = session.Histories.SetItem( second.Id, SceneHistory.Empty ),
            ViewPages = pages
        };
    }

    private static RectangleShape Box( Session session, int x, int y, Rgba color ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Size = new( Width, Height ),
        Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = color, Fill = color }
    };
}
