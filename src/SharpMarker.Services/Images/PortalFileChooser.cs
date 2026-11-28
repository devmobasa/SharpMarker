using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Portals;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Services.Images;

public abstract record FileChooserOutcome
{

    public WorkerNotice? Failure => this switch
    {
        Unavailable unavailable => unavailable.Message,
        Failed failed => failed.Message,
        Ended ended when ended.AfterRequest < TimeSpan.FromMilliseconds( 250 ) => new FixedWorkerNotice( WorkerNoticeId.FileChooserNotOpened ),
        _ => null
    };

    public sealed record Selected( string Path ) : FileChooserOutcome;

    public sealed record Cancelled : FileChooserOutcome;

    public sealed record Ended( TimeSpan AfterRequest ) : FileChooserOutcome;

    public sealed record Unavailable( WorkerNotice Message ) : FileChooserOutcome
    {
    }

    public sealed record Failed( WorkerNotice Message ) : FileChooserOutcome
    {
    }
}

public sealed class PortalFileChooser( ILogger logger, FileChooserText text, string? busAddress = null, TimeProvider? time = null )
{
    private const string PortalService = "org.freedesktop.portal.Desktop";

    private const string PortalPath = "/org/freedesktop/portal/desktop";

    public Task<FileChooserOutcome> OpenPngAsync( string title, CancellationToken stop ) => OpenAsync( title, ChosenFile.Image, stop );

    public Task<FileChooserOutcome> OpenSessionAsync( string title, CancellationToken stop ) => OpenAsync( title, ChosenFile.Session, stop );

    public Task<FileChooserOutcome> OpenPdfAsync( string title, CancellationToken stop ) => OpenAsync( title, ChosenFile.Pdf, stop );

    private async Task<FileChooserOutcome> OpenAsync( string title, ChosenFile chosen, CancellationToken stop )
    {
        var address = busAddress ?? Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS );
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return new FileChooserOutcome.Unavailable( WorkerNoticeId.SessionBusMissing );
        }

        using var connection = new DBusConnection( address );
        using var pending = new PortalRequest( connection, logger, time ?? TimeProvider.System );
        try
        {
            var response = await pending
                .RunAsync( token => OpenFileCall( connection, title, token, chosen ), TimeSpan.FromSeconds( 10 ), stop, waitForUser: true )
                .ConfigureAwait( false );

            var uris = response.Results.TryGetValue( LocalNames.Uris, out var value ) &&
                       value is { Type: VariantValueType.Array, ItemType: VariantValueType.String }
                ? value.GetArray<string>( )
                : null;

            return MapResponse( response.Code, uris, response.AfterRequest );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            return new FileChooserOutcome.Cancelled( );
        }
        catch ( DBusErrorReplyException error )
        {
            return MapCallError( error.ErrorName, error.ErrorMessage );
        }
        catch ( Exception error ) when ( error is DBusExceptionBase
                                            or PortalRequestException
                                            or TimeoutException
                                            or IOException
                                            or System.Net.Sockets.SocketException )
        {
            logger.LogWarning( error, "File chooser failed" );

            return new FileChooserOutcome.Failed( WorkerNoticeId.FileChooserIncomplete );
        }
    }

    internal static FileChooserOutcome MapResponse( uint code, IReadOnlyList<string>? uris, TimeSpan elapsed ) => code switch
    {
        1 => new FileChooserOutcome.Cancelled( ),
        2 => new FileChooserOutcome.Ended( elapsed ),
        0 when uris is { Count: 1 } && LocalFileUri.TryGetPath( uris[0], out var path, out _ ) => new FileChooserOutcome.Selected( path ),
        _ => new FileChooserOutcome.Failed( WorkerNoticeId.FileChooserSelectionInvalid )
    };

    internal static FileChooserOutcome MapCallError( string name, string message )
    {
        if ( PortalErrors.IsUnavailable( name ) )
        {
            return new FileChooserOutcome.Unavailable( new DiagnosticWorkerNotice( message ) );
        }

        return new FileChooserOutcome.Failed( new DiagnosticWorkerNotice( message ) );
    }

    private MessageBuffer OpenFileCall( DBusConnection connection, string title, string token, ChosenFile chosen )
    {
        var writer = connection.GetMessageWriter( );
        try
        {
            WriteOpenFile( ref writer, title, token, chosen );

            return writer.CreateMessage( );
        }
        finally
        {
            writer.Dispose( );
        }
    }

    private void WriteOpenFile( ref MessageWriter writer, string title, string token, ChosenFile chosen )
    {
        writer.WriteMethodCallHeader( PortalService, PortalPath, LocalNames.OrgFreedesktopPortalFileChooser, "OpenFile", LocalNames.SsaSv );
        writer.WriteString( string.Empty ); // No parent window: the overlay is hidden while the dialog is open.
        writer.WriteString( title );
        var entries = writer.WriteDictionaryStart( );
        writer.WriteDictionaryEntryStart( );
        writer.WriteString( JsonFields.HandleToken );
        writer.WriteVariantString( token );
        writer.WriteDictionaryEntryStart( );
        writer.WriteString( LocalNames.Modal );
        writer.WriteVariantBool( true );
        writer.WriteDictionaryEntryStart( );
        writer.WriteString( LocalNames.Multiple );
        writer.WriteVariantBool( false );
        writer.WriteDictionaryEntryStart( );
        writer.WriteString( LocalNames.Filters );
        writer.WriteSignature( "a(sa(us))" );
        var filters = writer.WriteArrayStart( DBusType.Struct );
        WriteFilter( ref writer, chosen );
        writer.WriteArrayEnd( filters );
        writer.WriteDictionaryEntryStart( );
        writer.WriteString( LocalNames.CurrentFilter );
        writer.WriteSignature( "(sa(us))" );
        WriteFilter( ref writer, chosen );
        writer.WriteDictionaryEnd( entries );
    }

    private string FilterCaption( ChosenFile chosen ) => chosen switch
    {
        ChosenFile.Session => text.SessionFilter,
        ChosenFile.Pdf => text.PdfFilter,
        _ => text.ImageFilter
    };

    private static string[] Patterns( ChosenFile chosen ) => chosen switch
    {
        ChosenFile.Session => ["*.wayscriber"],
        ChosenFile.Pdf => ["*.pdf"],
        _ => ["*.png", "*.jpg", "*.jpeg"]
    };

    private static string[] Mimes( ChosenFile chosen ) => chosen switch
    {
        ChosenFile.Session => [ProtocolNames.ApplicationOctetStream],
        ChosenFile.Pdf => [LocalNames.ApplicationPdf],
        _ => [DomainTokens.ProtocolNames.ImagePng, DomainTokens.ProtocolNames.ImageJpeg]
    };

    /// <summary>One glob and MIME filter for the requested image or session file type.</summary>
    private void WriteFilter( ref MessageWriter writer, ChosenFile chosen )
    {
        writer.WriteStructureStart( );
        writer.WriteString( FilterCaption( chosen ) );
        var patterns = writer.WriteArrayStart( DBusType.Struct );
        foreach ( var pattern in Patterns( chosen ) )
        {
            writer.WriteStructureStart( );
            writer.WriteUInt32( 0 );
            writer.WriteString( pattern );
        }

        foreach ( var mime in Mimes( chosen ) )
        {
            writer.WriteStructureStart( );
            writer.WriteUInt32( 1 );
            writer.WriteString( mime );
        }

        writer.WriteArrayEnd( patterns );
    }
}

internal enum ChosenFile
{
    Image, Session, Pdf
}

file static class LocalNames
{
    internal const string ApplicationPdf = "application/pdf";

    internal const string CurrentFilter = "current_filter";

    internal const string Filters = "filters";

    internal const string Modal = "modal";

    internal const string Multiple = "multiple";

    internal const string OrgFreedesktopPortalFileChooser = "org.freedesktop.portal.FileChooser";

    internal const string SsaSv = "ssa{sv}";

    internal const string Uris = "uris";
}
