namespace SharpMarker.Platform.Mac;

public sealed class MacRecordingException( MacCaptureFailure reason, string message ) : IOException( message )
{
    public MacCaptureFailure Reason { get; } = reason;
}

/// <summary>A stream owns its callback queue and writer until StopAsync drains them. Ready means the writer accepted a complete frame.</summary>
public interface IMacRecordingStream
{
    Task Ready { get; }

    Task StopAsync( );
}

/// <summary>Host-owned fragment discovery and temporary file storage. The retained source is never changed.</summary>
public interface IMacRecordingFiles
{
    /// <summary>Return a complete-fragment copy for an interrupted tail, or null when the source needs no repair.</summary>
    string? PrepareRecoveryCopy( string source, CancellationToken stop );

    /// <summary>Delete only the temporary recovery copy, after native export has released it.</summary>
    void DeleteRecoveryCopy( string path );
}

/// <summary>Public native media boundary. Start includes the application and cursor; remux never acquires desktop pixels.</summary>
public interface IMacRecordingBackend
{
    bool RequestAccessExplicit( );

    string DisplayKey( uint display );

    uint ResolveDisplay( string key );

    /// <summary>
    /// Cancellation before creation produces no stream. Once creation starts, return the owned stream even if cancelled;
    /// the caller must await StopAsync before deleting its take or releasing native ownership.
    /// </summary>
    Task<IMacRecordingStream> StartAsync( MacCaptureTarget target, string path, Action ended, CancellationToken stop );

    Task RemuxAsync( string source, string destination, IMacRecordingFiles files, CancellationToken stop );
}
