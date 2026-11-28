using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class OutputFocusRuntimeTests
{
    // Announcement, connector name and layout orders deliberately disagree with the registry-id order A, B, C.
    private static readonly FakeGlobal[] Outputs =
    [
        new( 130, "wl_output", 4, new( "A-HDMI", 1280, 720, -640, 0, 640, 360 ) ),
        new( 120, "wl_output", 4, new( "Z-DP", 800, 480, 0, 0, 400, 240 ) ),
        new( 140, "wl_output", 4, new( "C-DP", 960, 600, 400, 0, 480, 300 ) ),
        new( 150, "zxdg_output_manager_v1", 3 )
    ];

    [Fact]
    public void KeysRecreateTheSurfaceInRegistryOrderWithWrapAroundAndKeepSessionAndSelection( )
    {
        using var f = new RuntimeFixture( outputs: Outputs, outputName: "A-HDMI" );
        f.Controller.Execute( CommandNames.NewScene );
        f.Controller.Execute( CommandNames.EnterRectangleMode );
        f.Server.EnterPointer( 300, 100 );
        f.Server.LeftButton( true );
        f.Server.MovePointer( 350, 160 );
        f.Server.LeftButton( false );
        f.Pump( );
        Assert.Single( f.Controller.State.Scene.Shapes );
        f.Controller.Execute( CommandNames.EnterSelectMode );
        f.Controller.Execute( CommandNames.SelectAllObjects );
        var session = f.Controller.State.Session;
        var selection = f.Controller.State.Selection;

        Move( f, true );
        Assert.Equal( "C-DP", f.Runtime.CaptureGeometry.Name );
        Assert.Equal( new Size2( 480, 300 ), f.Controller.State.Viewport.Size );
        Move( f, true );
        Assert.Equal( "Z-DP", f.Runtime.CaptureGeometry.Name );
        Move( f, false );
        Assert.Equal( "C-DP", f.Runtime.CaptureGeometry.Name );
        Move( f, false );
        Assert.Equal( "A-HDMI", f.Runtime.CaptureGeometry.Name );
        Assert.Same( session, f.Controller.State.Session );
        Assert.Equal( selection, f.Controller.State.Selection );
        Assert.Equal( ["layer output A-HDMI", "layer output C-DP", "layer output Z-DP", "layer output C-DP", "layer output A-HDMI"],
            f.Server.Requests.Where( request => request.StartsWith( "layer output ", StringComparison.Ordinal ) ) );

        f.Controller.Execute( CommandNames.Undo );
        Assert.Empty( f.Controller.State.Scene.Shapes );
        f.Controller.Execute( CommandNames.Redo );
        Assert.Single( f.Controller.State.Scene.Shapes );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false, 3f, "damage buffer 0,0,1440,900" )]
    [InlineData( true, 1.6666666f, "damage buffer 0,0,800,500" )]
    public void ANewSurfaceHasFreshBuffersFullDamageNewScaleAndReflowedChrome( bool fractional, float scale, string fullDamage )
    {
        var outputs = Outputs.ToArray( );
        outputs[2] = outputs[2] with { Output = new( "C-DP", 800, 500, 400, 0, 480, 300 ) };
        if ( fractional )
        {
            outputs = [.. outputs, new( 151, "wp_fractional_scale_manager_v1", 1 ), new( 152, "wp_viewporter", 1 )];
        }

        using var f = new RuntimeFixture( outputs: outputs, outputName: "A-HDMI", fractional: fractional );
        f.Server.OutputScale( "C-DP", 3, true );
        f.Flush( );
        var before = f.Server.Requests.Count;
        Move( f, true );
        var requests = f.Server.Requests.Skip( before ).ToArray( );
        Assert.Equal( scale, f.Runtime.RasterScale, 5 );
        Assert.Contains( fullDamage, requests );
        Assert.Contains( "wl_surface.attach buffer", requests );
        Assert.Contains( "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive", requests );
        Assert.Equal( new Size2( 480, 300 ), f.Controller.State.Viewport.Size );
        if ( fractional )
        {
            Assert.Contains( "viewport 480,300", requests );
            Assert.Contains( "buffer scale 1", requests );
        }

        var nodes = f.Controller.Build( );
        var status = Assert.Single( nodes.Select( node => node.Payload ).OfType<StatusVisual>( ) );
        Assert.Contains( status.Segments, segment => segment is { Action: StatusAction.ActiveOutput, Label: "C-DP" } );
        Assert.All( status.Parts, part => Assert.InRange( part.Hit.Right, 0, 480 ) );
        Assert.NotNull( f.Runtime.ShownPixel( new( 470, 10 ) ) );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void EqualSizedOutputsStillGetAFullFrameAndKeyboardInputAfterReentry( )
    {
        var outputs = new[]
        {
            new FakeGlobal( 120, "wl_output", 4, new( "A", 800, 480, 0, 0, 400, 240 ) ),
            new FakeGlobal( 130, "wl_output", 4, new( "B", 800, 480, 400, 0, 400, 240 ) )
        };

        using var f = new RuntimeFixture( outputs: outputs, outputName: "A", textInput: true );
        f.Controller.Execute( CommandNames.EnterRectangleMode );
        var before = f.Server.Requests.Count;
        Move( f, true );
        Assert.Contains( "damage buffer 0,0,800,480", f.Server.Requests.Skip( before ) );
        f.Server.Chord( 33 ); // F still uses the original seat's keymap on the replacement surface.
        f.Pump( );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void ATransparentCaptureBarrierRefusesAQueuedMoveAndCanMoveAfterItEnds( )
    {
        using var f = new RuntimeFixture( outputs: Outputs, outputName: "A-HDMI" );
        var operation = new OperationId( 901 );
        Assert.True( f.Runtime.SuppressForCapture( operation, _ => { } ) );
        f.Runtime.FocusOutput( true );
        f.Pump( );
        Assert.Single( f.Server.Requests, request => request.StartsWith( "layer output ", StringComparison.Ordinal ) );
        Assert.Equal( "Finish the current operation before moving to another monitor", f.Controller.State.Notices.Text );
        f.Runtime.CancelCapture( operation );
        f.Pump( );
        f.Runtime.FocusOutput( true );
        f.Pump( );
        Assert.Single( f.Server.Requests, request => request.StartsWith( "layer output ", StringComparison.Ordinal ) );
        Assert.Equal( "Finish the current operation before moving to another monitor", f.Controller.State.Notices.Text );

        // Cancellation keeps the capture owner until its worker acknowledges completion, as ActiveApplication does.
        f.Runtime.CompleteCapture( operation );
        f.Pump( );
        Move( f, true );
        Assert.Equal( "C-DP", f.Runtime.CaptureGeometry.Name );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void AQueuedMoveRechecksHotplugAndConfigurationBeforeSettlingInput( )
    {
        using var f = new RuntimeFixture( outputs: Outputs, outputName: "A-HDMI" );
        f.Runtime.FocusOutput( true );
        var config = f.Controller.State.Config;
        f.Controller.ApplyConfiguration( config with { Overlay = config.Overlay with { MultiMonitor = false } } );
        f.Pump( );
        Assert.Equal( "A-HDMI", f.Runtime.CaptureGeometry.Name );
        Assert.Contains( f.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Moving between monitors is disabled in Settings" } );
        f.Controller.ApplyConfiguration( config );
        f.Server.RemoveGlobal( 120 );
        f.Server.RemoveGlobal( 140 );
        f.Flush( );
        Assert.Equal( 1, f.Controller.State.OutputCount );
        f.Runtime.FocusOutput( true );
        f.Pump( );
        Assert.Equal( "No other monitor is connected", f.Controller.State.Notices.Text );
        Assert.Equal( "A-HDMI", f.Runtime.CaptureGeometry.Name );
        Assert.Null( f.Server.Failure );
    }

    private static void Move( RuntimeFixture fixture, bool next )
    {
        fixture.Server.Chord( next ? 106u : 105u, 29, 56, 42 );
        fixture.Pump( );
        fixture.Server.EnterKeyboard( );
        fixture.Pump( );
    }
}
