using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SamplingPresentationTests
{
    [AvaloniaFact]
    public async Task ComposedFrameIsRequestedBeforeDesktopPixelsAreRead( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Result = ScreenSamplingTests.Grid( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        var composition = new DeferredComposition( );
        using var canvas = new PreviewCanvas( session, composition: composition );
        var window = new Window { Width = 400, Height = 300, Content = canvas };
        Assert.NotNull( session.SampleFrameRequested );
        try
        {
            window.Show( );
            canvas.Resume( );
            EditingTestHost.Pump( );
            ScreenSamplingTests.Pick( session, new( 200, 150 ) );
            Assert.Equal( 0, backend.Captures );
            var frame = Assert.Single( composition.Pending );
            frame.SetResult( );

            await session.CaptureWork;
            Assert.Equal( 1, backend.Captures );
            Assert.True( backend.Target!.IncludeApplication );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CancellationOrReplacementWhileWaitingForPresentationNeverReadsDesktop( bool replace )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        using var canvas = new PreviewCanvas( session );
        Assert.NotNull( session.SampleFrameRequested );
        var frame = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        session.SampleFrameRequested = _ => frame.Task;
        ScreenSamplingTests.Pick( session, new( 200, 150 ) );
        var work = session.CaptureWork;
        if ( replace )
        {
            session.Restore( session.Snapshot );
        }
        else
        {
            session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
        }

        frame.SetResult( );
        await work;
        Assert.Equal( 0, backend.Captures );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
    }

    [AvaloniaFact]
    public async Task AHiddenCanvasCannotSampleAnUnshownFrame( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        using var canvas = new PreviewCanvas( session );
        Assert.NotNull( session.SampleFrameRequested );

        ScreenSamplingTests.Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( 0, backend.Captures );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
    }

    [AvaloniaFact]
    public async Task DisposedCanvasRetiresItsPresentationAdapter( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        using var canvas = new PreviewCanvas( session );
        Assert.NotNull( session.SampleFrameRequested );

        canvas.Dispose( );

        Assert.Null( session.SampleFrameRequested );
        await session.CaptureWork;
    }

    [AvaloniaTheory]
    [InlineData( 60, 90 )]
    [InlineData( 60.25f, 90.75f )]
    public void PanelMapsCanvasPointsRelativeToTheSelectedDisplayWithANegativeOrigin( float x, float y )
    {
        using var host = new DisplayTestHost( );
        host.Panel.SelectDisplay( DisplayTestHost.External.Id );
        host.Draw( );
        Assert.NotNull( host.Session.SampleLocationRequested );
        var target = new PreviewCaptureTarget( 20, 800, 600, Environment.ProcessId );

        var location = host.Session.SampleLocationRequested( new( x, y ), target );

        Assert.NotNull( location );
        Assert.Equal( new Point2( x, y ), location.Point );
        Assert.Equal( new Size2( 800, 600 ), location.Size );
        Assert.Null( host.Session.SampleLocationRequested( new( 60, 90 ), target with { DisplayId = 10 } ) );
    }
}
