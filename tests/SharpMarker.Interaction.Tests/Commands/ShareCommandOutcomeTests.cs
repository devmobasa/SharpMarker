using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Share commands request the documented review, export or screenshot work and show its progress.</summary>
public sealed class ShareCommandOutcomeTests
{
    [Theory]
    [InlineData( CommandNames.ReviewCanvasPng, null, false )]
    [InlineData( CommandNames.ReviewAnnotatedScreenPng, "Ctrl+Alt+Shift+V", true )]
    public void ReviewKeyPreparesTheImageAndOpensTheReviewLightboxWhenItIsReady( string command, string? key, bool annotated )
    {
        var s = Drawn( );

        s.PressDefaultKeyOrRun( command, key );

        var preparation = Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );
        Assert.Equal( annotated, preparation.Annotated );
        Assert.Same( s.Session, preparation.Snapshot );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );

        s.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "review:image" );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
    }

    [Theory]
    [InlineData( CommandNames.SaveAnnotatedScreenPng, null, true, false )]
    [InlineData( CommandNames.CopyAnnotatedScreenPng, "Ctrl+Alt+Shift+D", true, true )]
    [InlineData( CommandNames.CopyCanvasPng, "Ctrl+Alt+Shift+E", false, true )]
    public void ExportKeyExportsTheActiveSceneSnapshotToItsDestination( string command, string? key, bool annotated, bool clipboard )
    {
        var s = Drawn( );

        s.PressDefaultKeyOrRun( command, key );

        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        Assert.Equal( annotated, export.Annotated );
        Assert.Equal( clipboard, export.Clipboard );
        Assert.Equal( s.Scene.Id, export.Scene );
        Assert.Same( s.Session, export.Snapshot );
        Assert.Contains( "export", s.Surfaces );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Export ) );
    }

    [Theory]
    [InlineData( "capture_full_screen", "Ctrl+Alt+F", "full", "default", "Copying screenshot…" )]
    [InlineData( "capture_active_window", "Ctrl+Shift+O", "window", "default", "Copying screenshot…" )]
    [InlineData( CommandNames.CaptureSelection, "Ctrl+Shift+I", "region", "default", "Copying screenshot…" )]
    [InlineData( CommandNames.CaptureClipboardFull, "Ctrl+C", "full", "clipboard", "Copying screenshot — closes when done" )]
    [InlineData( CommandNames.CaptureFileFull, "Ctrl+S", "full", "file", "Saving screenshot…" )]
    [InlineData( CommandNames.CaptureClipboardSelection, null, "region", "clipboard", "Copying screenshot — closes when done" )]
    [InlineData( CommandNames.CaptureFileSelection, "Ctrl+Shift+S", "region", "file", "Saving screenshot…" )]
    [InlineData( CommandNames.CaptureClipboardRegion, "Ctrl+6", "region", "clipboard", "Copying screenshot — closes when done" )]
    [InlineData( CommandNames.CaptureFileRegion, "Ctrl+Alt+6", "region", "file", "Saving screenshot…" )]
    public void ScreenshotKeyCapturesTheDocumentedAreaToTheDocumentedSink( string command, string? key, string area, string sink, string delivery )
    {
        var s = Scenario
            .Start( new( ) { Capture = new( ) { RegionReview = false } } )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( );

        s.PressDefaultKeyOrRun( command, key );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( area, capture.Area );
        Assert.Equal( sink, capture.Sink );
        Assert.Contains( "capture", s.Surfaces );

        s.Send( new AcquisitionFinished( 0, capture.Operation ) );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual visual && visual.Label == delivery );

        // The delivery service asks to exit after clipboard-only success (CaptureDeliveryTests); the overlay must honour it.
        var closes = sink == "clipboard";
        s.Complete( capture, new OperationMessage( "Screenshot delivered", closes ) );

        Assert.Equal( closes, s
            .Effects.OfType<Exit>( )
            .Any( ) );

        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    // One committed stroke, so every snapshot carries visible content.
    private static Scenario Drawn( ) => Scenario
        .Start( )
        .Press( 200, 200 )
        .Move( 260, 240 )
        .Release( );
}
