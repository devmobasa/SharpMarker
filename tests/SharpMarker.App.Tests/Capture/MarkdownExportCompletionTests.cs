using SharpMarker.App;
using SharpMarker.Services.Capture;

namespace SharpMarker.App.Tests;

/// <summary>
/// A board's Markdown export whose folder was published before its flush failed is saved: the notice offers the folder with the warning,
/// as a screenshot whose flush failed does. One that saved nothing is a failure.
/// </summary>
public sealed class MarkdownExportCompletionTests
{
    [Fact]
    public void AConfirmedExportOffersItsDocumentAndFolder( )
    {
        var path = Path.Combine( Path.GetTempPath( ), "board-folder", "board.md" );
        using var completion = MarkdownExportCompletion.From( new CaptureFileResult.Published( path ) );

        Assert.True( completion.TryGetValue( out var message ) );
        Assert.Equal( path, message.SavedPath );
        Assert.Equal( "Saved board as Markdown: " + Path.GetDirectoryName( path ), message.Describe( UiText.English ) );
    }

    [Fact]
    public void AFolderSavedBeforeItsFlushFailedIsOfferedWithTheWarning( )
    {
        var path = Path.Combine( Path.GetTempPath( ), "board-folder", "board.md" );
        var warning = new MarkdownExportNotice( MarkdownExportTextKey.DurabilityUnconfirmed, "Flush failed" );

        using var completion = MarkdownExportCompletion.From( new CaptureFileResult.PublishedUnconfirmed( path, warning ) );

        Assert.True( completion.TryGetValue( out var message ) );
        Assert.Equal( path, message.SavedPath );
        Assert.Equal( "The Markdown folder was saved, but its durability could not be confirmed: Flush failed", message.Describe( UiText.English ) );
    }

    [Fact]
    public void AnExportThatSavedNothingIsAFailure( )
    {
        var failure = new MarkdownExportNotice( MarkdownExportTextKey.Failed, "Disk full" );

        using var completion = MarkdownExportCompletion.From( new CaptureFileResult.NotPublished( failure ) );

        Assert.False( completion.TryGetValue( out _ ) );
        Assert.Equal( "The board could not be saved as Markdown: Disk full", completion.Failure?.Describe( UiText.English ) );
    }
}
