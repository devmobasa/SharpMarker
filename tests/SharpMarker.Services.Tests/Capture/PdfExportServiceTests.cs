using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

/// <summary>A PDF is made from the snapshot's scenes, one page each, and refuses a scene that is missing an image it shows.</summary>
public sealed class PdfExportServiceTests
{
    private static readonly Viewport Screen = new( new( 640, 400 ) );

    [Fact]
    public void EveryRequestedSceneIsAPage( )
    {
        var (session, first, second) = TwoScenes( );
        var progress = new List<(int Done, int Total)>( );

        var made = PdfExportService.Prepare( session, [new( first.Id, Screen ), new( second.Id, Screen )], "Session", 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken, progress: ( done, total ) => progress.Add( (done, total) ) );

        var pdf = Assert.IsType<byte[]>( made.Value );
        var text = Encoding.Latin1.GetString( pdf );
        Assert.StartsWith( "%PDF-", text );
        Assert.Contains( "/Count 2", text );
        Assert.Equal( [(1, 2), (2, 2)], progress );
    }

    [Fact]
    public void AMissingImageRefusesTheExportAndNamesItsSceneAmongSeveral( )
    {
        var (session, first, second) = TwoScenes( );
        var missing = new AssetId( new string( 'd', 64 ) );
        var pictured = second with { Background = new ImageBackground( missing, ImageFit.Contain ) { Frame = new( 0, 0, 640, 400 ) } };
        session = session with { Document = session.Document with { Scenes = [first, pictured] } };

        var several = PdfExportService.Prepare( session, [new( first.Id, Screen ), new( second.Id, Screen )], "Session", 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );

        var one = PdfExportService.Prepare( session, [new( second.Id, Screen )], "Picture", 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );

        var severalFailure = Assert.IsAssignableFrom<WorkerNotice>( several.Value );
        var oneFailure = Assert.IsAssignableFrom<WorkerNotice>( one.Value );
        Assert.Equal( "Picture: Image missing — Retry or remove the scene", severalFailure.Format( UiText.English ) );
        Assert.Equal( "Image missing — Retry or remove the scene", oneFailure.Format( UiText.English ) );
    }

    [Fact]
    public void ASceneThatIsGoneRefusesTheExport( )
    {
        var (session, _, _) = TwoScenes( );

        var made = PdfExportService.Prepare( session, [new( SceneId.New( ), Screen )], "Gone", 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );

        var failure = Assert.IsAssignableFrom<WorkerNotice>( made.Value );
        Assert.Equal( "A scene to export is gone", failure.Format( UiText.English ) );
    }

    [Fact]
    public void PaperOptionsReachTheWorkerAndAnImpossibleMarginReturnsAnExplanation( )
    {
        var (session, first, _) = TwoScenes( );
        var options = new PdfConfig { PageSize = PdfPageSize.Letter, Orientation = PdfOrientation.Portrait, Fit = PdfFit.FitViewportToPage };
        var made = PdfExportService.Prepare( session, [new( first.Id, Screen )], "Letter", 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken, options: options );

        var pdf = Assert.IsType<byte[]>( made.Value );
        Assert.Contains( "/MediaBox [0 0 612 792]", Encoding.Latin1.GetString( pdf ) );

        var refused = PdfExportService.Prepare( session, [new( first.Id, Screen )], "No room", 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken, options: options with
            {
                PageSize = PdfPageSize.Custom,
                CustomWidth = 20,
                CustomHeight = 20,
                PageMargin = 10
            } );

        var failure = Assert.IsAssignableFrom<WorkerNotice>( refused.Value );
        Assert.Equal( "The PDF could not be made: The PDF page margin leaves no room for content", failure.Format( UiText.English ) );
    }

    [Fact]
    public void CancellationStopsThePdfRatherThanReturningAFile( )
    {
        var (session, first, _) = TwoScenes( );
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );

        Assert.Throws<OperationCanceledException>( ( ) => PdfExportService.Prepare( session, [new( first.Id, Screen )], "Canceled", 1, _ => null,
            DateTimeOffset.UnixEpoch, stop.Token, options: new( ) { Labels = true } ) );
    }

    private static (Session Session, Scene First, Scene Second) TwoScenes( )
    {
        var session = Session.Create( );
        var first = session.Document.Scenes[0];
        var second = Scene.Create( "Picture", new BoardBackground( new( 12, 13, 16 ) ) );

        return (session with { Document = session.Document with { Scenes = [first, second] } }, first, second);
    }
}
