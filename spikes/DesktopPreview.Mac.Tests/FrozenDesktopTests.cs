using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class FrozenDesktopTests
{
    [Fact]
    public void FreezeEffectsHaveHostHandlers( )
    {
        Type[] effects = [typeof( CaptureBackground ), typeof( InstallFrozenAsset ), typeof( SwitchFrozenDesktop ), typeof( ClearFrozenAsset )];
        Assert.All( effects, type => Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[type].Handler ) );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.ToggleFreezeMonitor )]
    public async Task ExplicitFreezeDrawsVerifiedDevicePixelsWithoutChangingTheDocument( string command )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( CanvasSize, RetinaScale );
        var before = session.Snapshot;
        session.Execute( command );
        await session.CaptureWork;
        session.Render( );

        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Assert.True( session.Controller.State.Viewport.Frozen.Verified );
        Assert.Equal( ScreenCaptureTests.Target, backend.Target );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( CenterX, CenterY ) );
        Assert.Equal( SKColors.Blue, session.Target.GetPixel( session.Target.Width - 1, session.Target.Height - 1 ) );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
        Assert.Empty( session.ImageAssets );
        Assert.Empty( Directory.GetFiles( files.Path ) );

        var asset = session.Controller.State.Viewport.Frozen.Asset;
        session.Execute( CommandNames.ResetZoom );
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        session.Execute( command );
        session.Render( );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.False( session.HoldsImage( asset ) );
        Assert.Equal( 0, session.Target.GetPixel( CenterX, CenterY ).Alpha );
    }

    [AvaloniaFact]
    public async Task ZoomUsesOneCaptureAndResetReleasesItsPixels( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( CanvasSize, 1 );
        session.Execute( CommandNames.ZoomIn );
        await session.CaptureWork;
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        session.Execute( CommandNames.ZoomIn );
        session.Render( );
        Assert.Equal( 1, backend.Captures );
        Assert.True( session.Controller.State.Viewport.Zoom > 1 );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( CenterX, CenterY ) );

        var asset = session.Controller.State.Viewport.Frozen.Asset;
        session.Execute( CommandNames.ResetZoom );
        session.Render( );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.False( session.HoldsImage( asset ) );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.RedactionBlur, RedactionMode.Blur )]
    [InlineData( CommandNames.RedactionPixelate, RedactionMode.Pixelate )]
    public async Task VisualRedactionUsesFrozenDesktopAndUndoReleasesIt( string command, RedactionMode mode )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( CanvasSize, 1 );
        DrawRedaction( session, command );
        await session.CaptureWork;
        session.Render( );

        var shape = Assert.IsType<RedactionShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( mode, shape.Mode );
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( CenterX, CenterY ) );
        Assert.Empty( session.ImageAssets );
        Assert.Empty( session.Snapshot.Document.Assets );
        Assert.IsType<InheritBackground>( session.Snapshot.Document.Active.Background );
        Assert.Single( session.Snapshot.Histories[session.Snapshot.Document.ActiveScene].Undo );

        session.Execute( CommandNames.ResetZoom );
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        session.Execute( CommandNames.Undo );
        session.Render( );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        session.Execute( CommandNames.Redo );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task ExistingFreezeLendsPixelsToRedactionWithoutRecapture( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( CanvasSize, 1 );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;
        var frozen = session.Controller.State.Viewport.Frozen;
        Assert.NotNull( frozen );
        DrawRedaction( session, CommandNames.RedactionBlur );

        Assert.Same( frozen, session.Controller.State.Viewport.Frozen );
        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) ).Mode );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.RedactionSecure, RedactionMode.Secure )]
    [InlineData( CommandNames.RedactionBlackout, RedactionMode.BlackOut )]
    public void OpaqueRedactionNeedsNoDesktopPixels( string command, RedactionMode mode )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Resize( CanvasSize, 1 );
        DrawRedaction( session, command );

        Assert.Equal( mode, Assert.IsType<RedactionShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) ).Mode );
        Assert.Equal( 0, backend.Captures );
        Assert.Equal( 0, backend.Requests );
        Assert.Null( session.Controller.State.Viewport.Frozen );
    }

    internal static void DrawRedaction( PreviewSession session, string command = CommandNames.RedactionBlur )
    {
        session.Execute( CommandNames.EnterRedactionMode );
        session.Execute( command );
        session.Handle( new PointerButton( session.Now, new( 130, 300 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 200, 360 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 200, 360 ), MouseButton.Left, false, Modifiers.None ) );
    }

    internal static readonly Size2 CanvasSize = new( 960, 640 );

    private const int RetinaScale = 2;

    private const int CenterX = 160;

    private const int CenterY = 320;
}
