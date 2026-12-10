using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SpaceReadinessTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void SpaceChangeRevokesPendingDrawBeforeOrAfterCompositionStarts( bool composing )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var notifications = new FakeWorkspaceNotifications( );
        var source = new MacWorkspaceLifecycleSource( notifications );
        var displays = new FakeDisplays( );
        var composition = new DeferredComposition( );
        using var panel = new PreviewPanel( false, ( ) => { }, settingsPath: directory.File( "settings.json" ),
            lifecycleSource: source, displays: displays, composition: composition, readinessTime: new ReadinessTestTime( ) );

        try
        {
            panel.Show( );
            panel.ToggleDrawing( );
            if ( composing )
            {
                EditingTestHost.Pump( );
                Assert.NotEmpty( composition.Pending );
            }

            // Handle the native signal before a queued Render-priority composition can acquire input.
            notifications.Publish!( PreviewLifecycleSignal.SpaceChanged );
            EditingTestHost.Pump( );
            Assert.False( panel.IsInkVisible );
            Assert.False( displays.HasInput );
            CompleteFrames( composition );
            Assert.False( panel.IsInkVisible );
            Assert.False( panel.IsDrawing );

            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            CompleteFrames( composition );
            Assert.True( panel.IsDrawing );
            Assert.True( displays.HasInput );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private static void CompleteFrames( DeferredComposition composition )
    {
        while ( composition.Pending.TryDequeue( out var frame ) )
        {
            frame.SetResult( );
            EditingTestHost.Pump( );
        }
    }
}
