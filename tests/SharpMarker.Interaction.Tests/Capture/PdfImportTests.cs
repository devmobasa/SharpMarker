using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Importing a PDF shows its progress and Escape cancels it; a saving replay outlives a hidden overlay.</summary>
public sealed class PdfImportTests
{
    [Fact]
    public void EscapeCancelsAnImportThatIsRendering( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ImportPdf );
        var request = Assert.Single( s.Effects.OfType<ImportPdfFile>( ) );
        s.App.Handle( new OperationProgress( 0, request.Operation, 1, 10 ) );

        s.Key( TestKeys.Escape );

        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Operation );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
    }

    /// <summary>A long encode keeps going while the overlay is hidden, as a PDF export does.</summary>
    [Fact]
    public void HidingTheOverlayLeavesASavingReplayRunning( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.EnterRectangleMode );
        s.Press( 100, 100 ).Move( 200, 200 ).Release( ).Command( CommandNames.ExportReplayGif ).Command( CommandNames.ExportReplayGif );
        var request = Assert.Single( s.Effects.OfType<SaveReplay>( ) );

        var hidden = s.App.Suspend( );

        Assert.DoesNotContain( hidden.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Operation );
    }
}
