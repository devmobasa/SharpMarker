using System.Text;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

/// <summary>SVG files are made from the snapshot's scenes, one each, and an export refuses a scene that is gone or is missing an image.</summary>
public sealed class SvgExportServiceTests
{
    private static readonly Viewport Screen = new( new( 640, 400 ) );

    [Fact]
    public void AnEmptyPageRequestProducesAnEmptyPayloadWithoutFailure( )
    {
        var made = SvgExportService.Prepare( Session.Create( ), [], 1, _ => null, TestContext.Current.CancellationToken );

        var files = Assert.IsAssignableFrom<IReadOnlyList<SvgFile>>( made.Value );
        Assert.Empty( files );
    }

    [Fact]
    public void EveryRequestedPageIsAFileNamedForItsPage( )
    {
        var (session, first, second) = TwoScenes( );
        var progress = new List<(int Done, int Total)>( );

        var made = SvgExportService.Prepare( session, [new( first.Id, Screen ), new( second.Id, Screen )], 1, _ => null,
            TestContext.Current.CancellationToken, progress: ( done, total ) => progress.Add( (done, total) ) );

        var files = Assert.IsAssignableFrom<IReadOnlyList<SvgFile>>( made.Value );
        Assert.Equal( [first.Name, second.Name], files.Select( file => file.Page ) );
        Assert.All( files, file => Assert.StartsWith( "<svg", Encoding.UTF8.GetString( file.Svg ), StringComparison.Ordinal ) );
        Assert.Equal( [(1, 2), (2, 2)], progress );
    }

    [Fact]
    public void ASceneThatIsGoneRefusesTheExport( )
    {
        var (session, _, _) = TwoScenes( );

        var made = SvgExportService.Prepare( session, [new( SceneId.New( ), Screen )], 1, _ => null, TestContext.Current.CancellationToken );

        var failure = Assert.IsAssignableFrom<WorkerNotice>( made.Value );
        Assert.Equal( "A scene to export is gone", failure.Format( UiText.English ) );
    }

    [Fact]
    public void AMissingImageRefusesTheExportAndNamesItsSceneAmongSeveral( )
    {
        var (session, first, second) = TwoScenes( );
        var missing = new AssetId( new string( 'd', 64 ) );
        var pictured = second with { Background = new ImageBackground( missing, ImageFit.Contain ) { Frame = new( 0, 0, 640, 400 ) } };
        session = session with { Document = session.Document with { Scenes = [first, pictured] } };

        var pages = new PdfScene[] { new( first.Id, Screen ), new( second.Id, Screen ) };

        var made = SvgExportService.Prepare( session, pages, 1, _ => null, TestContext.Current.CancellationToken );

        var failure = Assert.IsAssignableFrom<WorkerNotice>( made.Value );
        Assert.Equal( "Picture: Image missing — Retry or remove the scene", failure.Format( UiText.English ) );
    }

    private static (Session Session, Scene First, Scene Second) TwoScenes( )
    {
        var session = Session.Create( );
        var first = session.Document.Scenes[0];
        var second = Scene.Create( "Picture", new BoardBackground( new( 12, 13, 16 ) ) );

        return (session with { Document = session.Document with { Scenes = [first, second] } }, first, second);
    }
}
