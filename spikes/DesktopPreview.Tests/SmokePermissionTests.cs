using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SmokePermissionTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SmokeNeverRequestsAccessEvenAfterRevocation( bool granted )
    {
        var native = new PermissionSpy( ) { Granted = granted };
        var smoke = new PreviewSmokeScreen( native, native, native );

        Assert.Equal( granted, smoke.RequestAccess( ) );
        Assert.Equal( granted, smoke.RequestAccessExplicit( ) );
        native.Granted = false;
        Assert.False( smoke.RequestAccess( ) );
        Assert.False( smoke.RequestAccessExplicit( ) );
        Assert.Equal( 0, native.Requests );
    }

    private sealed class PermissionSpy : IMacCaptureBackend, IMacRecordingBackend, IMacCaptureCatalog
    {
        internal bool Granted { get; set; }

        internal int Requests { get; private set; }

        public bool HasAccess( ) => Granted;

        public bool RequestAccess( )
        {
            Requests++;

            return Granted;
        }

        public bool RequestAccessExplicit( ) => RequestAccess( );

        public MacDesktopSnapshot Read( ) => throw new InvalidOperationException( );

        public Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop ) => throw new InvalidOperationException( );

        public string DisplayKey( uint display ) => throw new InvalidOperationException( );

        public uint ResolveDisplay( string key ) => throw new InvalidOperationException( );

        public Task<IMacRecordingStream> StartAsync( MacCaptureTarget target, string path, Action ended, CancellationToken stop ) =>
            throw new InvalidOperationException( );

        public Task RemuxAsync( string source, string destination, IMacRecordingFiles files, CancellationToken stop ) => throw new InvalidOperationException( );
    }
}
