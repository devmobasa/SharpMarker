using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class CaptureAreaTests
{
    [AvaloniaFact]
    public async Task ActiveWindowUsesExternalWindowBoundsAndRetinaPixels( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new AreaCaptureBackend( );
        var catalog = new AreaCaptureCatalog( );
        using var session = Session( files, clipboard, backend, catalog );
        session.Execute( CommandNames.CaptureActiveWindow );
        await session.CaptureWork;

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 4, png.Width );
        Assert.Equal( 2, png.Height );
        Assert.Equal( SKColors.Red, png.GetPixel( 0, 0 ) );
        Assert.Equal( new uint[] { 7 }, backend.Reads );
    }

    [AvaloniaFact]
    public async Task AllMonitorsStitchesNegativeOriginsMixedScalesAndTransparentGaps( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new AreaCaptureBackend( );
        var catalog = new AreaCaptureCatalog( );
        using var session = Session( files, clipboard, backend, catalog );
        session.Execute( CommandNames.CaptureAllMonitors );
        await session.CaptureWork;

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 12, png.Width );
        Assert.Equal( 8, png.Height );
        Assert.Equal( SKColors.Blue, png.GetPixel( 1, 0 ) );
        Assert.Equal( SKColors.Red, png.GetPixel( 5, 3 ) );
        Assert.Equal( 0, png.GetPixel( 0, 7 ).Alpha );
        Assert.Equal( new uint[] { 7, 9 }, backend.Reads );
    }

    [AvaloniaFact]
    public async Task WindowSnappingClipsToSelectedDisplayAndSkipsPreviewAndSystemWindows( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var catalog = new AreaCaptureCatalog( );
        var backend = new AreaCaptureBackend( );
        using var session = Session( files, clipboard, backend, catalog );
        session.Execute( CommandNames.CaptureClipboardRegion );
        await session.WindowWork;
        await session.CaptureWork;
        session.Handle( new PointerMoved( session.Now, new( 150, 150 ), PointerButtons.None, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 150, 150 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 150, 150 ), MouseButton.Left, false, Modifiers.None ) );
        await session.CaptureWork;

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 4, png.Width );
        Assert.Equal( 2, png.Height );
        Assert.Single( backend.Reads );
    }

    [AvaloniaTheory]
    [InlineData( "window" )]
    [InlineData( "monitors" )]
    public async Task GeometryChangeDuringCapturePublishesNothing( string area )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var catalog = new AreaCaptureCatalog( );
        var backend = new AreaCaptureBackend
        {
            Capturing = _ => catalog.Snapshot = catalog.Snapshot with
            {
                Displays = [AreaCaptureCatalog.Main with { Bounds = new( 1, 0, 400, 300 ) }, AreaCaptureCatalog.Other]
            }
        };
        using var session = Session( files, clipboard, backend, catalog );
        session.Execute( area == "window" ? CommandNames.CaptureActiveWindow : CommandNames.CaptureAllMonitors );
        await session.CaptureWork;

        Assert.Null( clipboard.Bytes );
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.NotEmpty( backend.Reads );
    }

    [AvaloniaFact]
    public async Task AnnotatedScreenshotAndFreshCanvasExportComposeInkWithoutChrome( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new AreaCaptureBackend( );
        using var session = Session( files, clipboard, backend, new AreaCaptureCatalog( ) );
        session.Execute( CommandNames.EnterRectangleMode );
        session.Execute( CommandNames.SetDrawingColor, new Rgba( 0, 255, 0, 255 ) );
        session.Execute( CommandNames.SetDrawingThickness, 20f );
        session.AddTestScene( );
        Assert.Single( session.Snapshot.Document.Active.Shapes );
        var before = session.Snapshot;
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { IncludeDrawings = true } }
        } );
        session.Execute( CommandNames.CaptureClipboardFull );
        await session.CaptureWork;
        AssertAnnotated( clipboard.Bytes );
        session.Execute( CommandNames.CopyAnnotatedScreenPng );
        await session.CaptureWork;
        AssertAnnotated( clipboard.Bytes );
        Assert.Equal( 2, backend.Reads.Count );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
    }

    [AvaloniaFact]
    public async Task ScreenshotDuringPracticeOmitsHiddenDrawingInk( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        using var session = Session( files, clipboard, new AreaCaptureBackend( ), new AreaCaptureCatalog( ) );
        session.Execute( CommandNames.EnterRectangleMode );
        session.Execute( CommandNames.SetDrawingColor, new Rgba( 0, 255, 0, 255 ) );
        session.Execute( CommandNames.SetDrawingThickness, 20f );
        session.AddTestScene( );
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { IncludeDrawings = true } }
        } );
        var original = session.Snapshot;
        session.Execute( CommandNames.ReplayTour );
        var displayed = session.Controller.State.Session;

        session.Execute( CommandNames.CaptureClipboardFull );
        await session.CaptureWork;

        Assert.Same( original.Document, session.Snapshot.Document );
        Assert.NotSame( original.Document, displayed.Document );
        var practice = clipboard.Bytes;
        Assert.NotNull( practice );

        session.Restore( displayed );
        session.Execute( CommandNames.CaptureClipboardFull );
        await session.CaptureWork;

        Assert.NotNull( clipboard.Bytes );
        Assert.NotSame( practice, clipboard.Bytes );
        using var captured = SKBitmap.Decode( practice );
        using var reference = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( reference.GetPixelSpan( ).ToArray( ), captured.GetPixelSpan( ).ToArray( ) );
    }

    internal static PreviewSession Session( ExportTestDirectory files, ExportTestClipboard clipboard, AreaCaptureBackend backend,
        AreaCaptureCatalog catalog )
    {
        var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ImageClipboard = clipboard,
            ScreenCapture = new PreviewScreenCapture( new( backend ), clipboard, catalog )
        } );
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        // The capture tests use a clipboard sink even for the shared default-sink commands.
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = session.Preferences.Authored.Capture with { CopyToClipboard = true } }
        } );

        return session;
    }

    private static void AssertAnnotated( byte[]? bytes )
    {
        Assert.NotNull( bytes );
        using var png = SKBitmap.Decode( bytes );
        Assert.Equal( 8, png.Width );
        Assert.Equal( 6, png.Height );
        Assert.Equal( SKColors.Red, png.GetPixel( 0, 0 ) );
        Assert.True( png.GetPixel( 3, 4 ).Green > 0 );
    }
}

internal sealed class AreaCaptureCatalog : IMacCaptureCatalog
{
    internal static readonly MacCaptureDisplay Main = new( 7, new( 0, 0, 400, 300 ), 8, 6 );

    internal static readonly MacCaptureDisplay Other = new( 9, new( -200, -100, 200, 200 ), 2, 2 );

    internal static readonly MacCaptureWindow External = new( 22, 4242, 0, 1, new( 100, 100, 200, 100 ) );

    internal MacDesktopSnapshot Snapshot { get; set; } = new( [Main, Other],
        [new( 11, Environment.ProcessId, 0, 1, new( 0, 0, 400, 300 ) ), new( 12, 4243, 20, 1, new( 0, 0, 400, 300 ) ), External], 4242 );

    internal Action? Reading { get; set; }

    public MacDesktopSnapshot Read( )
    {
        Reading?.Invoke( );

        return Snapshot;
    }
}

internal sealed class AreaCaptureBackend : IMacCaptureBackend
{
    internal List<uint> Reads { get; } = [];

    internal Action<MacCaptureTarget>? Capturing { get; init; }

    public bool HasAccess( ) => true;

    public bool RequestAccess( ) => throw new InvalidOperationException( "The test already has access." );

    public Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        Reads.Add( target.DisplayId );
        Capturing?.Invoke( target );
        var bytes = new byte[target.PixelWidth * target.PixelHeight * 4];
        for ( var pixel = 0; pixel < bytes.Length; pixel += 4 )
        {
            bytes[pixel + (target.DisplayId == 7 ? 2 : 0)] = byte.MaxValue;
            bytes[pixel + 3] = byte.MaxValue;
        }

        return Task.FromResult( new MacCaptureResult( new( target.DisplayId, target.PixelWidth, target.PixelHeight, bytes.ToImmutableArray( ) ) ) );
    }
}
