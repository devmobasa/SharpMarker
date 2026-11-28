using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

/// <summary>Diagnostics cannot open an authorization dialog, even if access is revoked between two operations.</summary>
internal sealed class PreviewSmokeScreen( IMacCaptureBackend capture, IMacCaptureCatalog catalog, IMacRecordingBackend recording ) :
    IMacCaptureBackend, IMacCaptureCatalog, IMacRecordingBackend
{
    internal static PreviewSmokeScreen Create( )
    {
        if ( !MacCaptureSupport.IsSupported )
        {
            throw new PlatformNotSupportedException( );
        }

        var native = new MacScreenCaptureBackend( );

        return new( native, native, native );
    }

    public bool HasAccess( ) => capture.HasAccess( );

    public bool RequestAccess( ) => HasAccess( );

    public bool RequestAccessExplicit( ) => HasAccess( );

    public MacDesktopSnapshot Read( ) => catalog.Read( );

    internal MacCaptureTarget ReadTarget( )
    {
        var desktop = Read( );
        var display = desktop.Displays.FirstOrDefault( );
        if ( display is null )
        {
            throw new InvalidOperationException( "No authorized display is available." );
        }

        return new( display.Id, display.PixelWidth, display.PixelHeight, Environment.ProcessId ) { ExpectedDisplay = display };
    }

    public Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop ) => capture.CaptureAsync( target, stop );

    public string DisplayKey( uint display ) => recording.DisplayKey( display );

    public uint ResolveDisplay( string key ) => recording.ResolveDisplay( key );

    public Task<IMacRecordingStream> StartAsync( MacCaptureTarget target, string path, Action ended, CancellationToken stop ) =>
        recording.StartAsync( target, path, ended, stop );

    public Task RemuxAsync( string source, string destination, IMacRecordingFiles files, CancellationToken stop ) =>
        recording.RemuxAsync( source, destination, files, stop );
}
