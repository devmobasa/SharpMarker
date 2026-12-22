using System.Globalization;
using System.Text;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

/// <summary>Serializes native ownership and private takes independently of the document and controller lifetime.</summary>
internal sealed class PreviewScreenRecording( string root, IMacRecordingBackend backend, string? home = null, PreviewFailures? failures = null )
    : IPreviewScreenRecording
{
    private readonly PreviewFailures _failures = failures ?? new( );

    private readonly SemaphoreSlim _gate = new( 1 );

    private FileStream? _lease;

    private IMacRecordingStream? _stream;

    private IDisposable? _controls;

    private string? _active;

    public bool AuthorizeExplicit( )
    {
        Dispatcher.UIThread.VerifyAccess( );

        return backend.RequestAccessExplicit( );
    }

    public async Task<OperationCompletion<RecordingBegun>> StartAsync( bool remember, Func<uint?, CancellationToken, Task<PreviewCaptureTarget?>> choose,
        Action ended, CancellationToken stop )
    {
        await _gate.WaitAsync( stop );
        try
        {
            stop.ThrowIfCancellationRequested( );
            var remembered = await Task.Run( ( ) => PrepareStart( remember ), stop );
            var target = await choose( remembered, stop );
            stop.ThrowIfCancellationRequested( );
            if ( target is null )
            {
                return new OperationFailure( WorkerNoticeId.RecordingCancelled );
            }

            var controls = target.SuppressRecordingControls?.Invoke( );
            try
            {
                var result = await Task.Run( ( ) => BeginAsync( target.ToMac( ) with { IncludeApplication = true }, remember, ended, stop ), stop );
                _controls = controls;
                controls = null;

                return result;
            }
            finally
            {
                controls?.Dispose( );
            }
        }
        catch ( MacRecordingException error )
        {
            return new OperationFailure( error.Reason.Notice( ) );
        }
        finally
        {
            _gate.Release( );
        }
    }

    private uint? PrepareStart( bool remember )
    {
        RequireLease( );
        if ( _active is not null )
        {
            throw new InvalidOperationException( "A recording is already running." );
        }

        return ReadRememberedDisplay( remember );
    }

    private async Task<OperationCompletion<RecordingBegun>> BeginAsync( MacCaptureTarget target, bool remember, Action ended, CancellationToken stop )
    {
        var folder = Path.Combine( root, Guid.NewGuid( ).ToString( GuidFormats.Compact, CultureInfo.InvariantCulture ) );
        Directory.CreateDirectory( folder );
        if ( !OperatingSystem.IsWindows( ) )
        {
            File.SetUnixFileMode( folder, RecordingFiles.PrivateDirectory );
        }

        _active = folder;
        try
        {
            _stream = await backend.StartAsync( target, Video( folder ), ended, stop );
            await _stream.Ready.WaitAsync( stop );
            stop.ThrowIfCancellationRequested( );
            if ( remember )
            {
                RememberDisplay( target.DisplayId );
            }

            return new RecordingBegun( );
        }
        catch
        {
            await EndActiveAsync( delete: true );

            throw;
        }
    }

    public async Task<OperationCompletion<OperationMessage>> FinishAsync( bool recover, CaptureConfig capture, CancellationToken stop )
    {
        await _gate.WaitAsync( stop );
        try
        {
            await Task.Run( RequireLease, stop );
            var active = _active;
            if ( !recover )
            {
                await EndActiveAsync( delete: false );
            }

            var takes = await Task.Run( ( ) => recover ? FindTakes( ) : ActiveTake( active ), stop );
            OperationCompletion<OperationMessage> result = new OperationFailure( WorkerNoticeId.RecordingFinishedEmpty );
            foreach ( var take in takes )
            {
                result.Dispose( );
                result = await Task.Run( ( ) => SaveAsync( take, capture, stop ), stop );
                if ( result.Failure is not null )
                {
                    break;
                }
            }

            return result;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // The exception's text is an English diagnostic from the file system or AVFoundation and can name a path, so nobody reads it.
            _failures.Report( PreviewFailureNames.RecordingSave, error );

            return new OperationFailure( new PreviewWorkerNotice( static text => text.HostFiles.RecordingNotSaved ) );
        }
        finally
        {
            _gate.Release( );
        }
    }

    private async Task<OperationCompletion<OperationMessage>> SaveAsync( string take, CaptureConfig capture, CancellationToken stop )
    {
        var temporary = Path.Combine( take, RecordingFiles.Remuxed );
        File.Delete( temporary );
        try
        {
            await backend.RemuxAsync( Video( take ), temporary, new PreviewRecordingFiles( ), stop );
            stop.ThrowIfCancellationRequested( );
            var path = await Task.Run( ( ) => Publish( temporary, capture, home ?? PreviewExportService.UserHome( ), stop ), stop );
            Directory.Delete( take, recursive: true );

            return new OperationMessage( new CaptureSavedNotice( Path.GetFileName( path ) ), false, path );
        }
        finally
        {
            if ( Directory.Exists( take ) )
            {
                File.Delete( temporary );
            }
        }
    }

    private static string Publish( string source, CaptureConfig capture, string home, CancellationToken stop )
    {
        var resolved = PreviewExportService.ResolveDirectory( capture.ScreenshotDirectory, home );
        var directory = CaptureFileSaver.PrepareDirectory( resolved );
        var temporary = Path.Combine( directory, RecordingFiles.PublishPrefix + Guid.NewGuid( ).ToString( GuidFormats.Compact ) );
        try
        {
            using ( var input = File.OpenRead( source ) )
            {
                using ( var output = new FileStream( temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None ) )
                {
                    input.CopyTo( output );
                    output.Flush( flushToDisk: true );
                }
            }

            stop.ThrowIfCancellationRequested( );
            var name = new CaptureName( RecordingFiles.Name, RecordingFiles.Name, RecordingFiles.Name );
            // A file whose folder was not confirmed on disk fails here, as it did before it came back with a warning, so the take stays.
            var unconfirmed = new FixedWorkerNotice( WorkerNoticeId.RecordingSavedUnconfirmed );
            var saved = new CaptureFileSaver( ).Publish( directory, capture.PdfFilenameTemplate, name, SharpMarker.Services.TokenNames.Mp4,
                temporary, DateTimeOffset.Now, unconfirmed );
            return saved switch
            {
                CaptureFileResult.Published confirmed => confirmed.Path,
                CaptureFileResult.PublishedUnconfirmed warning => throw new IOException( warning.Warning.Format( UiText.English ) ),
                CaptureFileResult.NotPublished failed => throw new IOException( failed.Failure.Format( UiText.English ) ),
                null => throw new InvalidOperationException( )
            };
        }
        finally
        {
            File.Delete( temporary );
        }
    }

    public async Task<bool> FindAsync( )
    {
        await _gate.WaitAsync( );
        try
        {
            return await Task.Run( TryFindUnfinishedTake );
        }
        finally
        {
            _gate.Release( );
        }
    }

    private bool TryFindUnfinishedTake( )
    {
        if ( !Directory.Exists( root ) )
        {
            return false;
        }

        RequireLease( );

        return FindTakes( ).Length != 0;
    }

    public async Task DiscardAsync( )
    {
        await _gate.WaitAsync( );
        try
        {
            await Task.Run( ( ) =>
            {
                RequireLease( );
                foreach ( var folder in FindTakes( ) )
                {
                    Directory.Delete( folder, recursive: true );
                }
            } );
        }
        finally
        {
            _gate.Release( );
        }
    }

    public async Task AbandonAsync( )
    {
        await _gate.WaitAsync( );
        try
        {
            await Task.Run( ( ) => EndActiveAsync( delete: true ) );
        }
        finally
        {
            _gate.Release( );
        }
    }

    public async Task ShutdownAsync( )
    {
        await _gate.WaitAsync( );
        try
        {
            await EndActiveAsync( delete: false );
        }
        finally
        {
            _lease?.Dispose( );
            _lease = null;
            _gate.Release( );
        }
    }

    private async Task EndActiveAsync( bool delete )
    {
        var stream = _stream;
        _stream = null;
        try
        {
            if ( stream is not null )
            {
                await stream.StopAsync( );
            }
        }
        finally
        {
            var active = _active;
            _active = null;
            var controls = _controls;
            _controls = null;
            if ( controls is not null )
            {
                await Dispatcher.UIThread.InvokeAsync( controls.Dispose );
            }

            if ( delete && active is not null )
            {
                Directory.Delete( active, recursive: true );
            }
        }
    }

    private void RequireLease( )
    {
        if ( _lease is not null )
        {
            return;
        }

        Directory.CreateDirectory( root );
        RejectLink( root );
        var path = Path.Combine( root, RecordingFiles.Lock );
        RejectLink( path );
        _lease = new( path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None );
    }

    private string[] FindTakes( ) => Directory.GetDirectories( root )
        .Where( TryReadTake )
        .Where( folder => folder != _active )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    private static string[] ActiveTake( string? folder ) => folder is not null && TryReadTake( folder ) ? [folder] : [];

    private static bool TryReadTake( string folder )
    {
        if ( !Guid.TryParseExact( Path.GetFileName( folder ), GuidFormats.Compact, out _ ) || IsLink( File.GetAttributes( folder ) ) )
        {
            return false;
        }

        var video = new FileInfo( Video( folder ) );

        return video.Exists && !IsLink( video.Attributes ) && video.Length > 0;
    }

    private uint? ReadRememberedDisplay( bool remember )
    {
        var path = Path.Combine( root, RecordingFiles.Display );
        RejectLink( path );
        if ( !remember )
        {
            File.Delete( path );

            return null;
        }

        if ( !File.Exists( path ) || new FileInfo( path ).Length > RecordingFiles.MaximumDisplayKeyBytes )
        {
            return null;
        }

        var display = backend.ResolveDisplay( File.ReadAllText( path ) );

        return display == 0 ? null : display;
    }

    private void RememberDisplay( uint display )
    {
        var path = Path.Combine( root, RecordingFiles.Display );
        RejectLink( path );
        PreviewFileIO.Publish( path, Encoding.UTF8.GetBytes( backend.DisplayKey( display ) ) );
    }

    private static string Video( string folder ) => Path.Combine( folder, RecordingFiles.Video );

    private static bool IsLink( FileAttributes attributes ) => (attributes & FileAttributes.ReparsePoint) != 0;

    private static void RejectLink( string path )
    {
        if ( (File.Exists( path ) || Directory.Exists( path )) && IsLink( File.GetAttributes( path ) ) )
        {
            throw new IOException( "Recording storage cannot be a symbolic link." );
        }
    }
}

internal static class RecordingFiles
{
    internal const string Video = "take.mp4";

    internal const string Remuxed = "finished.mp4";

    internal const string Name = "Recording";

    internal const string Display = "display";

    internal const string Lock = ".lock";

    internal const string PublishPrefix = ".recording-";

    internal const string Directory = "recordings";

    internal const int MaximumDisplayKeyBytes = 256;

    internal const UnixFileMode PrivateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
}
