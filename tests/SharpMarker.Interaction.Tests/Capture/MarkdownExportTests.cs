using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MarkdownExportTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CancelAcknowledgmentStillReportsCleanupFailureWithoutSavedActions( bool chinese )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: ui ).Command( CommandNames.SaveBoardMarkdown );
        var request = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Operation );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Export ) );
        var cleanup = new MarkdownExportNotice( MarkdownExportTextKey.CleanupFailed, "/tmp/.markdown.tmp-unfinished: Permission denied" );
        s.Effects.Clear( );
        s.Complete( request, OperationCompletion<OperationMessage>.Failed( cleanup ) );
        Assert.Equal( cleanup.Format( ui ), s.App.State.Notices.Text );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.Export ) );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        Assert.DoesNotContain( "saved", s.Surfaces );
    }

    [Theory]
    [InlineData( false, "Page {0}" )]
    [InlineData( true, "第 {0} 页" )]
    public void ExportCapturesThePageLabelInTheCurrentInterfaceLanguage( bool chinese, string expected )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: text ).Command( CommandNames.SaveBoardMarkdown );
        var request = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
        Assert.Equal( expected, request.PageLabelFormat );
    }

    [Fact]
    public void CommandCapturesEveryPageAndItsViewIncludingAnEntirelyBlankBoardAndRunsInBackgroundWithCancel( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.NewScene );
        var snapshot = s.Session;
        Assert.True( s.App.Availability( CommandNames.SaveBoardMarkdown ).Available );
        s.Command( CommandNames.SaveBoardMarkdown );
        var request = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
        Assert.Same( snapshot, request.Snapshot );
        Assert.Equal( "Whiteboard", request.Name );
        Assert.Equal( snapshot.Document.PagesOf( s.Scene.Board ).Select( page => page.Id ), request.Pages.Select( page => page.Scene ) );
        Assert.Equal( 2, request.Pages.Length );
        Assert.All( request.Pages, page => Assert.Equal( s.App.State.Viewport.Size, page.View.Size ) );
        Assert.Equal( "Save board as Markdown…", s.App.State.Operations.History[0].Name );
        s.App.Handle( new OperationProgress( 0, request.Operation, 1, 2 ) );
        Assert.Equal( (1, 2), (s.App.State.Operations.History[0].Done, s.App.State.Operations.History[0].Total) );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Operation );
        s.Effects.Clear( );
        s.Complete( request, new OperationMessage( "Saved Markdown", Exit: true ) );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        Assert.DoesNotContain( "saved", s.Surfaces );
    }

    [Fact]
    public void CapturedPageBodiesMatchActualWholePageClipboardRequestsByteForByte( )
    {
        var s = Scenario.Start( ).Command( CommandNames.EnterTextMode ).Press( 200, 200 ).Release( ).Text( "第一行\n第二行" )
            .Key( TestKeys.Escape ).Command( CommandNames.CopyAsMarkdown );
        var copy = Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        s.Complete( copy, OperationCompletion<ShapeClipboardResult>.Noted( new MarkdownCopiedNotice( copy.ItemCount ) ) );
        s.Command( CommandNames.SaveBoardMarkdown );
        var board = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
        var body = Assert.Single( board.PageText );
        Assert.Equal( "## " + s.Scene.Name + "\n\n" + body, copy.Text );
        Assert.Contains( "第一行", body );
    }

    [Theory]
    [InlineData( false, "[redacted]" )]
    [InlineData( true, "[已遮盖]" )]
    public void ATextUnderARedactionIsReplacedInTheExportAndInTheCopyInTheInterfaceLanguage( bool chinese, string expected )
    {
        var s = Scenario
            .Start( uiText: chinese ? UiText.SimplifiedChinese : UiText.English )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "The password" )
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionSecure )
            .Press( 150, 150 )
            .Move( 500, 300 )
            .Release( );

        s.Command( CommandNames.CopyAsMarkdown );
        var copy = Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        s.Complete( copy, OperationCompletion<ShapeClipboardResult>.Noted( new MarkdownCopiedNotice( copy.ItemCount ) ) );
        s.Command( CommandNames.SaveBoardMarkdown );
        var board = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );

        Assert.Equal( $"## {s.Scene.Name}\n\n{expected}\n", copy.Text );
        Assert.Equal( $"{expected}\n", Assert.Single( board.PageText ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SuccessfulExportShowsItsTranslatedFinishNoticeAndOpenFolderTargetsTheNewFolder( bool chinese )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        const string path = "/tmp/计划 & notes/board.md";
        var s = Scenario.Start( size: new( 1280, 800 ), uiText: ui ).Command( CommandNames.SaveBoardMarkdown );
        var request = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
        var notice = new MarkdownExportNotice( MarkdownExportTextKey.Saved, "/tmp/计划 & notes" );
        s.Complete( request, new OperationMessage( notice, savedPath: path ) );
        Assert.Contains( "saved", s.Surfaces );
        var nodes = s.App.Build( );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label == notice.Format( ui ) );
        var open = nodes.Single( node => node.Key.Owner == "saved:open" );
        Assert.Equal( ui.Feedback.OpenFolder, Assert.IsType<WidgetVisual>( open.Payload ).Label );

        s.Press( open.Bounds.Center.X, open.Bounds.Center.Y ).Release( );

        Assert.Equal( path, Assert.Single( s.Effects.OfType<OpenFolder>( ) ).File );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FailureNoticeReachesTheOwnerWithoutSavedActions( bool chinese )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: ui ).Command( CommandNames.SaveBoardMarkdown );
        var request = Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
        var failure = new MarkdownExportNotice( MarkdownExportTextKey.Failed, "No space left on device" );
        s.Complete( request, OperationCompletion<OperationMessage>.Failed( failure ) );
        Assert.Equal( failure.Format( ui ), s.App.State.Notices.Text );
        Assert.DoesNotContain( "saved", s.Surfaces );
    }
}
