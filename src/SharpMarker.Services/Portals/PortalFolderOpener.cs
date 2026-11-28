using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Operations;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Portals;

public sealed record PortalFolderResult( WorkerNotice? Failure, bool Unavailable = false );

/// <summary>
/// Shows a saved file's folder in the desktop's file manager through the OpenURI portal, and for the tray a folder, a file or a release
/// page. Nothing is started or owned here, so the application that opens outlives the overlay that asked for it.
/// </summary>
public sealed class PortalFolderOpener( ILogger logger, string? busAddress = null, TimeProvider? time = null )
{
    private const string PortalService = "org.freedesktop.portal.Desktop";

    private const string PortalPath = "/org/freedesktop/portal/desktop";

    /// <summary>What the portal is asked to open: the folder that holds a file, a folder, a file in its own application, or a web page.</summary>
    private enum Target
    {
        Containing, Directory, File, Page
    }

    /// <summary>Returns null once the portal has opened the folder that holds <paramref name="file"/>, else a short reason it could not.</summary>
    public async Task<WorkerNotice?> OpenAsync( string file, CancellationToken stop )
    {
        var result = await OpenTargetAsync( file, Target.Containing, stop )
            .ConfigureAwait( false );

        return result.Failure;
    }

    /// <summary>Opens the directory itself, rather than its parent, through OpenFile's directory-descriptor support.</summary>
    public Task<PortalFolderResult> OpenDirectoryAsync( string directory, CancellationToken stop ) => OpenTargetAsync( directory, Target.Directory, stop );

    /// <summary>
    /// Opens an existing file for editing in the application the desktop chooses for it, through OpenFile with the file's own descriptor,
    /// open for writing and exported writable, so even a sandboxed editor can save it.
    /// </summary>
    public Task<PortalFolderResult> OpenFileAsync( string file, CancellationToken stop ) => OpenTargetAsync( file, Target.File, stop );

    /// <summary>Shows an HTTPS page in the browser through OpenURI; the page is only shown, nothing is downloaded here.</summary>
    public Task<PortalFolderResult> OpenPageAsync( string page, CancellationToken stop ) => OpenTargetAsync( page, Target.Page, stop );

    private async Task<PortalFolderResult> OpenTargetAsync( string target, Target kind, CancellationToken stop )
    {
        var address = busAddress ?? Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS );
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return new( WorkerNoticeId.SessionBusMissing, true );
        }

        using var connection = new DBusConnection( address );
        using var pending = new PortalRequest( connection, logger, time ?? TimeProvider.System );
        try
        {
            // OpenURI refuses file URIs. OpenDirectory takes a read-only descriptor of the file and opens the folder that holds it;
            // a symbolic link in place of the saved file is refused rather than followed.
            using var descriptor = OpenDescriptor( target, kind );
            // Startup is bounded, but a file or page may show an application chooser, which waits for the user as the file chooser does.
            var response = await pending
                .RunAsync( token => OpenCall( connection, descriptor, target, token, kind ), TimeSpan.FromSeconds( LocalNames.OpenTimeoutSeconds ),
                    stop, waitForUser: kind is Target.File or Target.Page )
                .ConfigureAwait( false );

            return new( response.Code == 0 ? null : new FixedWorkerNotice( WorkerNoticeId.FileManagerNotOpened ) );
        }
        catch ( DBusErrorReplyException error )
        {
            return new( new DiagnosticWorkerNotice( error.ErrorMessage ), PortalErrors.IsUnavailable( error.ErrorName ) );
        }
        catch ( Exception error ) when ( error is DBusExceptionBase
                                            or PortalRequestException
                                            or TimeoutException
                                            or IOException
                                            or UnauthorizedAccessException
                                            or OperationCanceledException
                                            or System.Net.Sockets.SocketException )
        {
            logger.LogWarning( error, "Opening the folder failed" );

            return new( WorkerNoticeId.FolderNotOpened, true );
        }
    }

    /// <summary>
    /// A page needs no descriptor. A file the tray opens may be a link the user made, so it is resolved first, as a folder is, and it is
    /// opened for writing: it is the configuration, which the editor it opens in must be able to save, even a sandboxed one.
    /// </summary>
    private static SafeFileHandle? OpenDescriptor( string path, Target kind ) => kind switch
    {
        Target.Directory => NativeFiles.OpenDirectory( NativeFiles.ResolvePath( path ) ),
        Target.File => NativeFiles.OpenRegular( NativeFiles.ResolvePath( path ), writable: true ),
        Target.Containing => NativeFiles.OpenRegular( Path.GetFullPath( path ) ),
        _ => null
    };

    /// <summary>The message owns <paramref name="descriptor"/> once written and closes it after sending; disposing it again is harmless.</summary>
    private static MessageBuffer OpenCall( DBusConnection connection, SafeFileHandle? descriptor, string page, string token, Target kind )
    {
        var writer = connection.GetMessageWriter( );
        try
        {
            writer.WriteMethodCallHeader( PortalService, PortalPath, LocalNames.OrgFreedesktopPortalOpenURI, Method( kind ),
                kind == Target.Page ? LocalNames.SsaSv : LocalNames.ShaSv );

            writer.WriteString( string.Empty );
            if ( descriptor is null )
            {
                writer.WriteString( page );
            }
            else
            {
                writer.WriteHandle( descriptor );
            }

            var entries = writer.WriteDictionaryStart( );
            writer.WriteDictionaryEntryStart( );
            writer.WriteString( JsonFields.HandleToken );
            writer.WriteVariantString( token );
            if ( kind == Target.File )
            {
                // The document portal exports the file writable only when asked, for a descriptor open for writing.
                writer.WriteDictionaryEntryStart( );
                writer.WriteString( LocalNames.Writable );
                writer.WriteVariantBool( true );
            }

            writer.WriteDictionaryEnd( entries );

            return writer.CreateMessage( );
        }
        finally
        {
            writer.Dispose( );
        }
    }

    private static string Method( Target kind ) => kind switch
    {
        Target.Containing => LocalNames.OpenDirectory,
        Target.Page => LocalNames.OpenUri,
        _ => LocalNames.OpenFile
    };
}

file static class LocalNames
{
    internal const string OpenDirectory = "OpenDirectory";

    internal const string OpenFile = "OpenFile";

    internal const int OpenTimeoutSeconds = 5;

    internal const string OpenUri = "OpenURI";

    internal const string OrgFreedesktopPortalOpenURI = "org.freedesktop.portal.OpenURI";

    internal const string ShaSv = "sha{sv}";

    internal const string SsaSv = "ssa{sv}";

    internal const string Writable = "writable";
}
