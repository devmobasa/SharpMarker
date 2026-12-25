using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class DisplayCaptureTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReportAProblemSavesTheCaptureEvenIfDebugInformationIsUnavailable( bool fails )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        using var session = CreateSession( files, clipboard, new( ), new( ) );
        var directory = Path.Combine( files.Path, "screenshots" );
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { ScreenshotDirectory = directory, IncludeDrawings = false } }
        } );
        session.DiagnosticsRequested = ( ) =>
        {
            if ( fails )
            {
                throw new IOException( "Test capture diagnostics" );
            }

            return "Test capture diagnostics";
        };

        session.Execute( CommandNames.ReportProblem );
        await session.CaptureWork;

        var root = Path.Combine( files.Path, "profile", "problem-reports" );
        var bundle = Assert.Single( Directory.GetDirectories( root ) );
        Assert.False( Directory.Exists( Path.Combine( files.Path, "capture-bundles" ) ) );
        Assert.True( File.Exists( Path.Combine( bundle, "ready" ) ) );
        Assert.False( File.Exists( Path.Combine( bundle, "log-tail.txt" ) ) );
        var debug = File.ReadAllText( Path.Combine( bundle, "debug-info.txt" ) );
        Assert.Contains( fails ? "No information was available." : "Test capture diagnostics", debug, StringComparison.Ordinal );
        var labels = session.Controller
            .Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( widget => widget.Label );
        Assert.Contains( labels, label => label.Contains( "image, marks, summary", StringComparison.Ordinal ) && label.Contains( bundle ) );
        Assert.Contains( session.Controller.UiText.Feedback.OpenFolder, labels );
        Assert.Null( clipboard.Bytes );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task FullScreenCaptureRespectsTheDrawingsSetting( bool include )
    {
        using var files = new ExportTestDirectory( );
        var display = Target.Display with { Bounds = new( 0, 0, 400, 300 ), BackingScale = 1, LayoutScale = 1 };
        var target = Target with { Display = display };
        var lease = new TestLease( );
        var windowsExcluded = false;
        var source = new FrameSource { Read = _ => FullFrame( target, windowsExcluded && !lease.Released ) };
        using var session = CreateSession( files, new( ), source, lease );
        session.ExcludeDisplayCaptureWindowsRequested = ( ) =>
        {
            windowsExcluded = true;

            return lease;
        };
        session.DisplayCaptureTargetRequested = ( ) => target;
        session.DisplayRegionAlignmentRequested = _ => true;
        session.Resize( new( 400, 300 ), 1 );
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { IncludeDrawings = include } }
        } );
        var at = new Point2( 200, 150 );
        session.Handle( new PointerButton( session.Now, at, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 260, 150 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 260, 150 ), MouseButton.Left, false, Modifiers.None ) );

        session.Execute( CommandNames.CaptureFullScreen );
        await session.CaptureWork;

        Assert.Single( session.Snapshot.Document.Active.Shapes );
        using var bitmap = SKBitmap.Decode( Assert.Single( Directory.GetFiles( files.Path ) ) );
        Assert.Equal( !include, bitmap.GetPixel( 230, 150 ) == SKColors.Black );
        Assert.Equal( (400, 300), (bitmap.Width, bitmap.Height) );
        var stroke = new SKRectI( 190, 140, 271, 161 );
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            for ( var x = 0; x < bitmap.Width; x++ )
            {
                if ( !include || !stroke.Contains( x, y ) )
                {
                    Assert.Equal( SKColors.Black, bitmap.GetPixel( x, y ) );
                }
            }
        }
    }

    private static PreviewDisplayCaptureResult FullFrame( PreviewDisplayCaptureTarget target, bool windowsExcluded )
    {
        using var bitmap = new SKBitmap( target.Display.Bounds.Width, target.Display.Bounds.Height, SKColorType.Bgra8888, SKAlphaType.Opaque );
        bitmap.Erase( SKColors.Black );
        if ( !windowsExcluded )
        {
            bitmap.SetPixel( 3, 3, SKColors.White );
        }

        var pixels = new RasterPixels( bitmap.Width, bitmap.Height, bitmap.GetPixelSpan( ).ToArray( ) );

        return new( new( target, TimeSpan.Zero, pixels ) );
    }

    [AvaloniaFact]
    public async Task TheNormalScreenshotCommandDeliversTheSelectedDisplaysNativePixels( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var source = new FrameSource( );
        var lease = new TestLease( );
        using var session = CreateSession( files, clipboard, source, lease );

        session.Execute( CommandNames.CaptureFullScreen );
        await session.CaptureWork;

        Assert.True( session.Controller.DirectCapture );
        Assert.Equal( Target, source.Requested );
        Assert.True( lease.Released );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        var file = Assert.Single( Directory.GetFiles( files.Path ) );
        Assert.EndsWith( ".png", file, StringComparison.Ordinal );
        Assert.Equal( File.ReadAllBytes( file ), clipboard.Bytes );
        using var bitmap = SKBitmap.Decode( file );
        Assert.Equal( 2, bitmap.Width );
        Assert.Equal( 1, bitmap.Height );
        Assert.Equal( SKColors.Red, bitmap.GetPixel( 0, 0 ) );
        Assert.Equal( SKColors.Blue, bitmap.GetPixel( 1, 0 ) );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.CaptureClipboardFull, false, true, false )]
    [InlineData( CommandNames.CaptureFileFull, true, true, true )]
    [InlineData( CommandNames.CaptureFileFull, false, false, true )]
    public async Task FullScreenDeliveryUsesScreenshotExitPolicyAndKeepsThePngFormat( string command, bool exit, bool hides, bool saves )
    {
        using var files = new ExportTestDirectory( );
        using var session = CreateSession( files, new( ), new( ), new( ) );
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { ExitAfterCapture = exit, Format = "jpeg" } }
        } );
        var hidden = false;
        session.HideRequested += ( ) => hidden = true;

        session.Execute( command );
        await session.CaptureWork;

        Assert.Equal( hides, hidden );
        Assert.Equal( saves ? 1 : 0, Directory.GetFiles( files.Path, "*.png" ).Length );
        Assert.Empty( Directory.GetFiles( files.Path, "*.jpg" ) );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ChangedDisplayGeometryOrCancellationDiscardsInFlightFrames( bool cancel )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var pending = new TaskCompletionSource<PreviewDisplayCaptureResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        var source = new FrameSource { Pending = pending.Task };
        var lease = new TestLease( );
        using var session = CreateSession( files, clipboard, source, lease );

        session.Execute( CommandNames.CaptureFullScreen );
        Assert.False( lease.Released );
        if ( cancel )
        {
            session.Suspend( );
            Assert.True( source.Stop.IsCancellationRequested );
        }
        else
        {
            session.DisplayCaptureTargetRequested = ( ) => Target with { Revision = Target.Revision + 1 };
        }

        pending.SetResult( Frame( Target ) );
        await session.CaptureWork;

        Assert.True( lease.Released );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.Null( clipboard.Bytes );
    }

    [AvaloniaTheory]
    [InlineData( false, CommandNames.CaptureFullScreen )]
    [InlineData( true, CommandNames.CaptureActiveWindow )]
    [InlineData( true, CommandNames.CaptureAllMonitors )]
    [InlineData( true, CommandNames.CaptureRegionInteractive )]
    [InlineData( true, CommandNames.CopyAnnotatedScreenPng )]
    public void UnsupportedCommandsDoNotStartAcquisition( bool available, string command )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var source = new FrameSource { IsAvailable = available };
        using var session = CreateSession( files, clipboard, source, new( ) );

        session.Execute( command );

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Null( source.Requested );
        var reason = command == CommandNames.CaptureRegionInteractive ? "full drawing overlay" : "unavailable";
        Assert.Contains( reason, session.Controller.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
        Assert.Null( clipboard.Bytes );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task RefusedOrFailingWindowSuppressionPreventsFrameAcquisition( bool fails )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var source = new FrameSource( );
        using var session = CreateSession( files, clipboard, source, new( ) );
        session.ExcludeDisplayCaptureWindowsRequested = fails ? ( ) => throw new InvalidOperationException( "Display affinity failed." ) : ( ) => null;

        session.Execute( CommandNames.CaptureFullScreen );
        await session.CaptureWork;

        Assert.Null( source.Requested );
        Assert.Null( clipboard.Bytes );
        Assert.Contains( "remove its windows", session.Notice, StringComparison.Ordinal );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    private static PreviewSession CreateSession( ExportTestDirectory files, ExportTestClipboard clipboard, FrameSource source, TestLease lease )
    {
        var session = new PreviewSession( new PreviewSessionServices
        {
            ImageClipboard = clipboard,
            DisplayCapture = source,
            ReportProfile = Path.Combine( files.Path, "profile" )
        } )
        {
            DisplayCaptureTargetRequested = ( ) => Target,
            ExcludeDisplayCaptureWindowsRequested = ( ) => lease
        };
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { CopyToClipboard = true } }
        } );

        return session;
    }

    private static PreviewDisplayCaptureResult Frame( PreviewDisplayCaptureTarget target )
    {
        byte[] bgra = [0, 0, 255, 255, 255, 0, 0, 255];

        return new( new( target, TimeSpan.FromSeconds( 1 ), new RasterPixels( 2, 1, bgra ) ) );
    }

    private static readonly PreviewDisplayCaptureTarget Target = new( new( 213, "Display", new( -2, 0, 2, 1 ), 1.5, 1.5 ), 17 );

    private sealed class FrameSource : IPreviewDisplayCapture
    {
        public bool IsAvailable { get; init; } = true;

        internal Task<PreviewDisplayCaptureResult>? Pending { get; init; }

        internal Func<PreviewDisplayCaptureTarget, PreviewDisplayCaptureResult>? Read { get; init; }

        internal PreviewDisplayCaptureTarget? Requested { get; private set; }

        internal CancellationToken Stop { get; private set; }

        public Task<PreviewDisplayCaptureResult> CaptureAsync( PreviewDisplayCaptureTarget target, CancellationToken stop )
        {
            Requested = target;
            Stop = stop;

            return Pending ?? Task.FromResult( Read?.Invoke( target ) ?? Frame( target ) );
        }
    }

    private sealed class TestLease : IDisposable
    {
        internal bool Released { get; private set; }

        public void Dispose( ) => Released = true;
    }
}
