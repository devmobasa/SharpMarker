using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class ScreenCaptureTests
{
    [Fact]
    public void StatusNeverRequestsPermissionOrCaptures( )
    {
        var backend = new FakeMacCaptureBackend { Granted = false };
        var capture = new MacScreenCapture( backend );

        Assert.False( capture.HasAccess( ) );
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
    }

    [Fact]
    public async Task DenialIsTypedAndNeverStartsCapture( )
    {
        var backend = new FakeMacCaptureBackend { Granted = false };
        var result = await new MacScreenCapture( backend ).CaptureExplicitAsync( Target, CancellationToken.None );

        Assert.Equal( MacCaptureFailure.PermissionDenied, result.Failure );
        Assert.Null( result.Frame );
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 0, backend.Captures );
    }

    [Fact]
    public async Task ExplicitRetryRechecksGrantAndRevocation( )
    {
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        var capture = new MacScreenCapture( backend );
        Assert.Equal( MacCaptureFailure.None, (await capture.CaptureExplicitAsync( Target, CancellationToken.None )).Failure );
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( Target, backend.Target );

        backend.Granted = false;
        backend.GrantOnRequest = false;
        Assert.Equal( MacCaptureFailure.PermissionDenied, (await capture.CaptureExplicitAsync( Target, CancellationToken.None )).Failure );
        Assert.Equal( 2, backend.Requests );
        Assert.Equal( 1, backend.Captures );
    }

    [Theory]
    [InlineData( 2, 8, 6, 192 )]
    [InlineData( 7, 4, 3, 48 )]
    [InlineData( 7, 8, 6, 191 )]
    public async Task WrongDisplaySizeOrIncompletePixelsCannotBeDelivered( uint id, int width, int height, int bytes )
    {
        var backend = new FakeMacCaptureBackend { Result = new( new( id, width, height, new byte[bytes].ToImmutableArray( ) ) ) };
        var result = await new MacScreenCapture( backend ).CaptureExplicitAsync( Target, CancellationToken.None );

        Assert.Equal( MacCaptureFailure.DisplayChanged, result.Failure );
        Assert.Null( result.Frame );
    }

    [Fact]
    public async Task InvalidGeometryOrUnknownOverlayRefusesBeforePermission( )
    {
        var backend = new FakeMacCaptureBackend { Granted = false };
        var capture = new MacScreenCapture( backend );
        Assert.Equal( MacCaptureFailure.DisplayChanged,
            (await capture.CaptureExplicitAsync( Target with { PixelWidth = 0 }, CancellationToken.None )).Failure );
        Assert.Equal( MacCaptureFailure.OverlayUnavailable,
            (await capture.CaptureExplicitAsync( Target with { ExcludedProcessId = 0 }, CancellationToken.None )).Failure );
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
    }

    [Theory]
    [InlineData( "clipboard", false, true )]
    [InlineData( "file", true, false )]
    [InlineData( "both", true, true )]
    [InlineData( "default", true, false )]
    public async Task CaptureDeliversSelectedDevicePixelsToRequestedSinks( string sink, bool saves, bool copies )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new FakeMacCaptureBackend( );
        var service = new PreviewScreenCapture( new( backend ), clipboard );
        using var result = await service.RunAsync( PreviewTarget, sink, files.Config, new( "Page" ), CancellationToken.None );

        Assert.Null( result.Failure );
        Assert.True( result.TryGetValue( out var message ) );
        Assert.Equal( saves, message.SavedPath is not null );
        Assert.Equal( copies, clipboard.Bytes is not null );
        Assert.Equal( sink == "clipboard", message.Exit );
        var bytes = clipboard.Bytes;
        if ( message.SavedPath is { } path )
        {
            bytes = File.ReadAllBytes( path );
        }

        Assert.NotNull( bytes );
        using var image = SKBitmap.Decode( bytes );
        Assert.Equal( 8, image.Width );
        Assert.Equal( 6, image.Height );
        var expected = Enumerable.Repeat( SKColors.Red, 8 * 6 - 1 ).Append( SKColors.Blue );
        Assert.Equal( expected, image.Pixels );
        Assert.Equal( Target, backend.Target );
    }

    [Fact]
    public async Task JpegFileStillCopiesPngAndPreservesEarlierFiles( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var service = new PreviewScreenCapture( new( new FakeMacCaptureBackend( ) ), clipboard );
        var config = files.Config with { Format = "jpeg" };
        using var first = await service.RunAsync( PreviewTarget, "both", config, new( "Page" ), CancellationToken.None );
        using var next = await service.RunAsync( PreviewTarget, "file", config, new( "Page" ), CancellationToken.None );

        Assert.True( first.TryGetValue( out var message ) );
        Assert.EndsWith( ".jpg", message.SavedPath, StringComparison.Ordinal );
        using var file = SKCodec.Create( message.SavedPath );
        Assert.Equal( SKEncodedImageFormat.Jpeg, file.EncodedFormat );
        using var data = SKData.CreateCopy( clipboard.Bytes! );
        using var copied = SKCodec.Create( data );
        Assert.Equal( SKEncodedImageFormat.Png, copied.EncodedFormat );
        using var savedPixels = SKBitmap.Decode( message.SavedPath );
        using var copiedPixels = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( savedPixels.GetPixelSpan( ).ToArray( ), copiedPixels.GetPixelSpan( ).ToArray( ) );
        Assert.Equal( 2, Directory.GetFiles( files.Path ).Length );
        Assert.Null( next.Failure );
    }

    [AvaloniaFact]
    public async Task DenialReleasesSlotAndPublishesNoticeOnOwnerThread( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Session( backend, files );
        var owner = Environment.CurrentManagedThreadId;
        session.HostNoticeChanged += _ => Assert.Equal( owner, Environment.CurrentManagedThreadId );
        session.Execute( CommandNames.CaptureClipboardFull );
        await session.CaptureWork;

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.True( session.CapturePermissionDenied );
        Assert.Contains( "System Settings", session.Notice, StringComparison.Ordinal );
        Assert.Contains( "Retry", session.Notice, StringComparison.Ordinal );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReplacementOrDisposalRejectsLatePixelsBeforeDelivery( bool dispose )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        var clipboard = new ExportTestClipboard( );
        using var session = Session( backend, files, clipboard );
        session.Execute( CommandNames.CaptureFullScreen );
        var work = session.CaptureWork;
        if ( dispose )
        {
            session.Dispose( );
        }
        else
        {
            session.Restore( session.Snapshot );
        }

        backend.Pending.SetResult( FakeMacCaptureBackend.Pixels( ) );
        await work;
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.Null( clipboard.Bytes );
    }

    [AvaloniaTheory]
    [InlineData( "window" )]
    [InlineData( "monitors" )]
    [InlineData( "region" )]
    public async Task MissingWindowOrMonitorCatalogAndUnpickedRegionNeverBecomeFullDisplayCapture( string area )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = Session( backend, files );
        session.AddTestScene( );
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { IncludeDrawings = false } }
        } );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations );
        session.Apply( Outcome.With( new CaptureScreen( admission.Id, area, "clipboard" ) ) );
        await session.CaptureWork;

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Equal( 0, backend.Captures );
        Assert.Equal( 0, backend.Requests );
    }

    internal static readonly MacCaptureTarget Target = new( 7, 8, 6, Environment.ProcessId );

    /// <summary>The same target in the preview's own terms, for shared code.</summary>
    internal static readonly PreviewCaptureTarget PreviewTarget = Target.ToPreview( );

    internal static PreviewSession Session( FakeMacCaptureBackend backend, ExportTestDirectory files, ExportTestClipboard? clipboard = null,
        TimeProvider? time = null )
    {
        var images = clipboard ?? new ExportTestClipboard( );
        var launcher = new PreviewLauncher( ( _, _ ) => Task.CompletedTask );
        var session = new PreviewSession( new PreviewSessionServices
        {
            Time = time ?? new ReadinessTestTime( ),
            ImageClipboard = images,
            Launcher = launcher,
            ScreenCapture = new PreviewScreenCapture( new( backend ), images )
        } );
        session.CaptureTargetRequested = ( ) => PreviewTarget;
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = files.Config } } );

        return session;
    }
}

internal sealed class FakeMacCaptureBackend : IMacCaptureBackend
{
    internal bool Granted { get; set; } = true;

    internal bool GrantOnRequest { get; set; }

    internal int Requests { get; private set; }

    internal int Captures { get; private set; }

    internal MacCaptureTarget? Target { get; private set; }

    internal MacCaptureResult Result { get; init; } = Pixels( );

    internal TaskCompletionSource<MacCaptureResult>? Pending { get; init; }

    internal Action? Requesting { get; set; }

    internal Action? Capturing { get; set; }

    public bool HasAccess( ) => Granted;

    public bool RequestAccess( )
    {
        Requests++;
        Requesting?.Invoke( );
        Granted = GrantOnRequest;

        return Granted;
    }

    public Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop )
    {
        Captures++;
        Target = target;
        Capturing?.Invoke( );

        return Pending?.Task ?? Task.FromResult( Result );
    }

    internal static MacCaptureResult Pixels( )
    {
        var bytes = new byte[8 * 6 * 4];
        for ( var pixel = 0; pixel < bytes.Length; pixel += 4 )
        {
            bytes[pixel + 2] = byte.MaxValue;
            bytes[pixel + 3] = byte.MaxValue;
        }

        bytes[^4] = byte.MaxValue;
        bytes[^2] = 0;

        return new( new( 7, 8, 6, bytes.ToImmutableArray( ) ) );
    }
}
