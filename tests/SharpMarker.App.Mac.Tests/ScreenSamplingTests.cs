using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class ScreenSamplingTests
{
    [Fact]
    public void SamplingHasAHostHandler( )
    {
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[typeof( SampleScreen )].Handler );
    }

    [AvaloniaTheory]
    [InlineData( 0, 0, 0, 0 )]
    [InlineData( 399.9f, 0, 7, 0 )]
    [InlineData( 0, 299.9f, 0, 5 )]
    [InlineData( 399.9f, 299.9f, 7, 5 )]
    [InlineData( 225.1f, 175.1f, 4, 3 )]
    public async Task EyedropperMapsSurfacePointsToDevicePixelsWithoutChangingDocumentOrSuppressingInk( float x, float y, byte red, byte green )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Result = Grid( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 1.5f );
        var before = session.Snapshot;
        session.AcquisitionRequested += ( ) => throw new InvalidOperationException( "Sampling must keep ink visible." );

        Pick( session, new( x, y ) );
        await session.CaptureWork;

        Assert.Equal( new Rgba( red, green, 91 ), Colour( session ) );
        Assert.Equal( 1, backend.Captures );
        Assert.Equal( 0, backend.Requests );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "eyedropper" );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task FailedDesktopReadUsesOnlyOpaqueOwnedPixels( bool opaque )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 2 );
        var before = Colour( session );
        session.Target!.Erase( opaque ? new SKColor( 21, 43, 65 ) : new SKColor( 21, 43, 65, 127 ) );

        Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( opaque ? new Rgba( 21, 43, 65 ) : before, Colour( session ) );
        Assert.Equal( !opaque, session.CapturePermissionDenied );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.Equal( 0, backend.Captures );
        Assert.Equal( opaque ? 0 : 1, backend.Requests );
        if ( !opaque )
        {
            Assert.Contains( "System Settings", session.Notice, StringComparison.Ordinal );
        }
    }

    [AvaloniaFact]
    public async Task DirectCompositeWinsOverOwnedInkAndUsesSrgbChannelOrder( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Result = Grid( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 2 );
        session.Target!.Erase( SKColors.White );

        Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( new Rgba( 4, 3, 91 ), Colour( session ) );
        Assert.Equal( 1, backend.Captures );
        Assert.True( backend.Target!.IncludeApplication );
    }

    [AvaloniaFact]
    public async Task MissingBackendStillSamplesAnOpaqueBoard( )
    {
        using var files = new ExportTestDirectory( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = new ReadinessTestTime( ) } );
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = files.Config } } );
        session.Resize( new( 400, 300 ), 1 );
        session.Target!.Erase( new SKColor( 11, 22, 33 ) );

        Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( new Rgba( 11, 22, 33 ), Colour( session ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
    }

    [AvaloniaTheory]
    [InlineData( "escape" )]
    [InlineData( "hide" )]
    [InlineData( "replace" )]
    [InlineData( "dispose" )]
    [InlineData( "deadline" )]
    [InlineData( "resize" )]
    public async Task RetiredPickRejectsLatePixelsAndCannotChangeTheNextToolColour( string retire )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        var backend = new FakeMacCaptureBackend { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        using var session = ScreenCaptureTests.Session( backend, files, time: time );
        session.Resize( new( 400, 300 ), 2 );
        var before = Colour( session );
        Pick( session, new( 200, 150 ) );
        var work = session.CaptureWork;
        Assert.Equal( 1, backend.Captures );

        Retire( session, time, retire );
        backend.Pending.SetResult( Grid( ) );
        await work;

        Assert.Equal( before, Colour( session ) );
        if ( retire != "dispose" )
        {
            Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        }

        Assert.Equal( 0, time.ActiveTimers );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaFact]
    public async Task WrongDisplayCannotSupplyAColour( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Result = Grid( ) with { Frame = Grid( ).Frame! with { DisplayId = 8 } } };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 2 );
        var before = Colour( session );

        Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( 1, backend.Captures );
        Assert.Equal( before, Colour( session ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.Contains( "display", session.Notice, StringComparison.OrdinalIgnoreCase );
    }

    [AvaloniaFact]
    public async Task PickerEyedropperPreviewsItsColourUntilTheSharedPickerCommits( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Result = Grid( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 2 );
        var before = Colour( session );
        session.Apply( session.Controller.OpenColorPicker( ) );
        session.Apply( session.Controller.BeginEyedropper( ) );
        session.Handle( new PointerButton( session.Now, new( 200, 150 ), MouseButton.Left, true, Modifiers.None ) );
        await session.CaptureWork;

        Assert.Equal( before, Colour( session ) );
        session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
        Assert.Equal( new Rgba( 4, 3, 91 ), Colour( session ) );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task PermissionRetryReopensTheEyedropperInsteadOfTakingAScreenshot( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, Result = Grid( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 2 );
        Pick( session, new( 200, 150 ) );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );

        backend.Granted = true;
        session.RetryScreenCapture( );
        Assert.Contains( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "eyedropper" );
        session.Handle( new PointerButton( session.Now, new( 200, 150 ), MouseButton.Left, true, Modifiers.None ) );
        await session.CaptureWork;

        Assert.Equal( new Rgba( 4, 3, 91 ), Colour( session ) );
        Assert.False( session.CapturePermissionDenied );
        Assert.Equal( 1, backend.Captures );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaFact]
    public async Task PermissionRetryInsideThePickerKeepsTheExistingColourEdit( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, Result = Grid( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( new( 400, 300 ), 2 );
        var before = Colour( session );
        session.Apply( session.Controller.OpenColorPicker( ) );
        session.Apply( session.Controller.BeginEyedropper( ) );
        session.Handle( new PointerButton( session.Now, new( 200, 150 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 200, 150 ), MouseButton.Left, false, Modifiers.None ) );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );
        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "eyedropper" );

        backend.Granted = true;
        session.RetryScreenCapture( );
        Assert.Contains( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "eyedropper" );
        session.Handle( new PointerButton( session.Now, new( 200, 150 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 200, 150 ), MouseButton.Left, false, Modifiers.None ) );
        await session.CaptureWork;

        Assert.Equal( before, Colour( session ) );
        session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
        Assert.Equal( new Rgba( 4, 3, 91 ), Colour( session ) );
        Assert.Equal( 1, backend.Captures );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    internal static void Pick( PreviewSession session, Point2 point )
    {
        session.Execute( CommandNames.PickScreenColor );
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, false, Modifiers.None ) );
    }

    internal static Rgba Colour( PreviewSession session ) => session.Snapshot.Tools.StyleFor( Tool.Pen ).Stroke;

    internal static MacCaptureResult Grid( )
    {
        var bytes = new byte[GridWidth * GridHeight * PreviewSizes.BytesPerPixel];
        for ( byte y = 0; y < GridHeight; y++ )
        {
            for ( byte x = 0; x < GridWidth; x++ )
            {
                var offset = (y * GridWidth + x) * PreviewSizes.BytesPerPixel;
                bytes[offset] = GridBlue;
                bytes[offset + 1] = y;
                bytes[offset + 2] = x;
                bytes[offset + 3] = byte.MaxValue;
            }
        }

        return new( new( 7, GridWidth, GridHeight, bytes.ToImmutableArray( ) ) );
    }

    private static void Retire( PreviewSession session, ReadinessTestTime time, string reason )
    {
        switch ( reason )
        {
            case "escape":
                session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );

                break;
            case "hide":
                session.Suspend( );

                break;
            case "replace":
                session.Restore( session.Snapshot );

                break;
            case "dispose":
                session.Dispose( );

                break;
            case "deadline":
                time.Advance( ExpiredSampleMilliseconds );
                EditingTestHost.Pump( );

                break;
            case "resize":
                session.Resize( new( 800, 600 ), 1 );

                break;
        }
    }

    private const int GridWidth = 8;

    private const int GridHeight = 6;

    private const byte GridBlue = 91;

    private const int ExpiredSampleMilliseconds = 31000;
}
