using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Save page as PDF, Save board as PDF and Save all boards as PDF ask the owner for a PDF of a page per page, each at the screen's size and
/// a board where it was moved to, named after the page and its board, the board, or the session; a page with nothing on it has nothing to
/// export.
/// </summary>
public sealed class PdfExportTests
{
    private static readonly Size2 Screen = new( 1280, 800 );

    [Fact]
    public void SaveSceneAsPdfAsksForTheCurrentSceneAtTheScreensSize( )
    {
        var s = Scenario
            .Start( size: Screen )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        s.Command( CommandNames.SaveScenePdf );

        var request = Assert.Single( s.Effects.OfType<SavePdf>( ) );
        var page = Assert.Single( request.Pages );
        Assert.Equal( s.Scene.Id, page.Scene );
        Assert.Equal( Screen, page.View.Size );
        Assert.Equal( default, page.View.Offset );
        Assert.Equal( "Transparent - Page 1", request.Name );
        Assert.Equal( ("Transparent", "Page 1"), (request.Board, request.Page) );
        Assert.Same( s.Session, request.Snapshot );
        Assert.Contains( OperationSpecs.For( OperationSlot.Export )
            .Surface.Value, s.Surfaces );
    }

    /// <summary>
    /// Every page, board by board, each board where it was moved to; a blank page, such as the live desktop's usually empty one, is left out.
    /// </summary>
    [Fact]
    public void SaveAllScenesAsPdfAsksForEveryPageWithSomethingOnItEachBoardWhereItWasMovedTo( )
    {
        var s = Scenario
            .Start( size: Screen )
            .Command( CommandNames.ToggleWhiteboard )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        s
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 350, 275 )
            .Move( 300, 250 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        var moved = s.Scene.Id;
        s
            .Command( CommandNames.NewScene )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        s.Command( CommandNames.SaveAllScenesPdf );

        var request = Assert.Single( s.Effects.OfType<SavePdf>( ) );
        Assert.Equal( s
            .Session.Document.PagesOf( BoardId.Whiteboard )
            .Select( scene => scene.Id ), request.Pages.Select( page => page.Scene ) );

        Assert.Equal( 3, s.Session.Document.Scenes.Length );
        Assert.Equal( new Vector2( 100, 50 ), request.Pages.Single( page => page.Scene == moved )
            .View.Offset );

        Assert.Equal( default, request.Pages.Single( page => page.Scene == s.Scene.Id )
            .View.Offset );

        Assert.All( request.Pages, page => Assert.Equal( Screen, page.View.Size ) );
        Assert.Equal( s.Session.Info.Name, request.Name );
        Assert.Equal( ("all boards", "all pages"), (request.Board, request.Page) );
    }

    /// <summary>The shown board's pages with something on them, in order, named after the board; a blank page of it is left out.</summary>
    [Fact]
    public void SaveBoardAsPdfAsksForTheShownBoardsPagesWithSomethingOnThem( )
    {
        var s = Scenario
            .Start( size: Screen )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( )
            .Command( CommandNames.ToggleWhiteboard )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        var pages = s
            .Session.Document.PagesOf( BoardId.Whiteboard )
            .ToArray( );

        s.Command( CommandNames.SaveBoardPdf );

        var request = Assert.Single( s.Effects.OfType<SavePdf>( ) );
        Assert.Equal( [pages[0].Id, pages[2].Id], request.Pages.Select( page => page.Scene ) );
        Assert.Equal( "Whiteboard", request.Name );
        Assert.Equal( ("Whiteboard", "all pages"), (request.Board, request.Page) );
    }

    /// <summary>The scene shown carries where its board stands now, even before it is kept for another scene.</summary>
    [Fact]
    public void TheCurrentBoardIsWhereItStandsNow( )
    {
        var s = Scenario
            .Start( size: Screen )
            .Command( CommandNames.ToggleBlackboard )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        s
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 420, 330 )
            .Move( 440, 360 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        s.Command( CommandNames.SaveScenePdf );

        Assert.Equal( s.App.State.Viewport.Offset, Assert.Single( Assert.Single( s.Effects.OfType<SavePdf>( ) )
                .Pages )
            .View.Offset );

        Assert.Equal( new Vector2( -40, -60 ), s.App.State.Viewport.Offset );
    }

    [Fact]
    public void ASceneWithNothingOnItHasNothingToExport( )
    {
        var s = Scenario.Start( size: Screen );

        Assert.Equal( "Nothing on this page to export", s.App.Availability( CommandNames.SaveScenePdf )
            .Text );

        Assert.Equal( "Nothing on this board to export", s.App.Availability( CommandNames.SaveBoardPdf )
            .Text );

        Assert.Equal( "Nothing on any page to export", s.App.Availability( CommandNames.SaveAllScenesPdf )
            .Text );

        s.Command( CommandNames.SaveScenePdf );
        Assert.Empty( s.Effects.OfType<SavePdf>( ) );
        Assert.Equal( "Nothing on this page to export", s.App.State.Notices.Text );

        s
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( )
            .Command( CommandNames.NewScene );

        Assert.False( s.App.Availability( CommandNames.SaveScenePdf )
            .Available );

        Assert.True( s.App.Availability( CommandNames.SaveBoardPdf )
            .Available );

        Assert.True( s.App.Availability( CommandNames.SaveAllScenesPdf )
            .Available );
    }

    [Fact]
    public void DisabledCaptureRefusesPdfExportByName( )
    {
        var s = Scenario
            .Start( new AppConfig { Capture = new( ) { Enabled = false } }, size: Screen )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        Assert.Equal( "PDF export is disabled in config.", s.App.Availability( CommandNames.SaveScenePdf )
            .Text );

        Assert.Equal( "PDF export is disabled in config.", s.App.Availability( CommandNames.SaveBoardPdf )
            .Text );

        Assert.Equal( "PDF export is disabled in config.", s.App.Availability( CommandNames.SaveAllScenesPdf )
            .Text );
    }

    [Fact]
    public void ASavedPdfGetsTheSavedToast( )
    {
        const string saved = "/home/me/Pictures/Scene 1_2026-10-17_101500.pdf";
        var s = Scenario
            .Start( size: Screen )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( )
            .Command( CommandNames.SaveScenePdf );

        s.Complete( s
            .Effects.OfType<SavePdf>( )
            .Last( ), new OperationMessage( "Saved Scene 1_2026-10-17_101500.pdf", SavedPath: saved ) );

        Assert.Contains( "saved", s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Saved Scene 1_2026-10-17_101500.pdf" } );
    }

    [Fact]
    public void EscapeCancelsAPdfExport( )
    {
        var s = Scenario
            .Start( size: Screen )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( )
            .Command( CommandNames.SaveScenePdf );

        var request = Assert.Single( s.Effects.OfType<SavePdf>( ) );

        s.Key( TestKeys.Escape );

        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Operation );
        s.Effects.Clear( );
        s.Complete( request, new OperationMessage( "Saved PDF", Exit: true ) );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
    }
}
