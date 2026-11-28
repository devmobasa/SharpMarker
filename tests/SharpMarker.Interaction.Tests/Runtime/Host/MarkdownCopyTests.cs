using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MarkdownCopyTests
{
    [Theory]
    [InlineData( false, "Copied 2 text items as Markdown", "There is no text to copy" )]
    [InlineData( true, "已将 2 个文本项复制为 Markdown", "没有可复制的文本" )]
    public void WholePageWritesOnlyTheCurrentPageAndReportsCompletionInTheOwnersLanguage( bool chinese, string copied, string empty )
    {
        var s = Start( chinese );
        var before = s.Session;
        s.Command( CommandNames.CopyAsMarkdown );
        var copy = Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        Assert.Equal( "## Current / 当前\n\nFirst\n\n第二 👋\n", copy.Text );
        Assert.Equal( 2, copy.ItemCount );
        Assert.Empty( s.Effects.OfType<CopyShapes>( ) );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );

        s.Complete( copy, OperationCompletion<ShapeClipboardResult>.Noted( new MarkdownCopiedNotice( copy.ItemCount ) ) );
        Assert.Equal( copied, s.App.State.Notices.Text );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
        Assert.Same( before, s.Session );
        Assert.Empty( s.App.State.Selection );

        s.Command( CommandNames.NewScene ).Command( CommandNames.CopyAsMarkdown );
        Assert.Equal( empty, s.App.State.Notices.Text );
        Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
    }

    [Fact]
    public void SelectedTextCopiesWithoutAHeadingAndCtrlCStillCopiesStructuredShapes( )
    {
        var s = Start( );
        var selected = s.Scene.Shapes[1];
        s.App.State.Selection = [selected.Id];
        var before = s.Session;
        s.Command( CommandNames.CopyAsMarkdown );
        var markdown = Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        Assert.Equal( "第二 👋\n", markdown.Text );
        Assert.Equal( 1, markdown.ItemCount );
        s.Complete( markdown, OperationCompletion<ShapeClipboardResult>.Noted( new MarkdownCopiedNotice( markdown.ItemCount ) ) );
        Assert.Equal( "Copied 1 text item as Markdown", s.App.State.Notices.Text );

        s.Key( TestKeys.CtrlC );
        var shapes = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        Assert.Equal( selected, Assert.Single( shapes.Shapes ) );
        Assert.Same( before, shapes.Snapshot );
        Assert.False( shapes.Cut );
        Assert.False( shapes.AsImage );
        Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        Assert.Equal( new[] { selected.Id }, s.App.State.Selection );
        Assert.Same( before, s.Session );
    }

    [Fact]
    public void SelectionOfOnlyANumberDoesNotFallBackToThePageOrWriteTheClipboard( )
    {
        var s = Start( );
        s.App.State.Selection = [s.Scene.Shapes[2].Id];
        s.Command( CommandNames.CopyAsMarkdown );
        Assert.Empty( s.Effects.OfType<CopyMarkdown>( ) );
        Assert.Equal( "There is no text to copy", s.App.State.Notices.Text );
    }

    [Fact]
    public void GroupsExpandForMarkdownAndTheCommandIsRefusedDuringAnotherClipboardOperation( )
    {
        var s = Start( );
        var group = GroupId.New( );
        var shapes = s.Scene.Shapes.SetItem( 0, s.Scene.Shapes[0] with { Group = group } );
        shapes = shapes.SetItem( 1, shapes[1] with { Group = group } );
        var page = s.Scene with { Shapes = shapes };
        var session = s.Session with { Document = s.Session.Document with { Scenes = [page] } };
        s = Scenario.Start( session: session );
        s.App.State.Selection = [shapes[0].Id];
        s.Command( CommandNames.CopyAsMarkdown );
        var copy = Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );
        Assert.Equal( "First\n\n第二 👋\n", copy.Text );
        s.Command( CommandNames.CopyAsMarkdown );
        Assert.Single( s.Effects.OfType<CopyMarkdown>( ) );

        s.Complete( copy, new OperationFailure( WorkerNoticeId.ClipboardCopyFailed ) );
        Assert.Equal( UiText.English.Workers.Messages[WorkerNoticeId.ClipboardCopyFailed], s.App.State.Notices.Text );
        Assert.True( s.App.Availability( CommandNames.CopyAsMarkdown ).Available );
    }

    private static Scenario Start( bool chinese = false )
    {
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Text );
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Style = style,
            TextStyle = new( "Sans", 20 ),
            Text = "First"
        };
        var second = text with { Id = ShapeId.New( ), Text = "第二 👋", Placement = new( new( 100, 200 ), 0 ) };
        var number = new CalloutShape { Id = ShapeId.New( ), Placement = default, Style = style, Number = 8 };
        var page = session.Document.Active with { Name = "Current / 当前", Shapes = [text, second, number], NextCallout = 9 };
        var other = Scene.Create( "Other" ) with { Shapes = [text with { Id = ShapeId.New( ), Text = "never copy another page" }] };
        session = session with { Document = session.Document with { Scenes = [page, other] } };

        return Scenario.Start( session: session, uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
    }
}
