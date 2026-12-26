using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Portals;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

public sealed class PortalCaptureService( ILogger logger, string? busAddress = null )
{
    private readonly TimeProvider _clock = TimeProvider.System;

    internal PortalCaptureService( ILogger logger, string? busAddress, TimeProvider clock ) : this( logger, busAddress ) =>
        _clock = clock;

    public async Task<CaptureResult> CaptureAsync( string area, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var address = busAddress ?? Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS );
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return new( null, WorkerNoticeId.CaptureSessionBusMissing );
        }

        using var connection = new DBusConnection( address );
        using var pending = new PortalRequest( connection, logger, _clock );
        try
        {
            var response = await pending
                .RunAsync( token => Screenshot( connection, area, token ), TimeSpan.FromSeconds( 10 ), stop, waitForUser: true )
                .ConfigureAwait( false );

            if ( response.Code != 0 )
            {
                return new( null, response.Code == 1 ? WorkerNoticeId.CaptureCanceled : WorkerNoticeId.PortalScreenshotRefused, response.Code == 1 );
            }

            if ( !response.Results.TryGetValue( LocalNames.Uri, out var value ) ||
                 value.Type != VariantValueType.String ||
                 !LocalFileUri.TryGetPath( value.GetString( ), out var path, out _ ) )
            {
                return new( null, WorkerNoticeId.PortalScreenshotNotLocal );
            }

            var bytes = BoundedRegularFiles.Read( path, 64 * 1024 * 1024 * 4 + 4096, stop );

            return bytes.Length > 0 ? new( bytes, null ) : new( null, WorkerNoticeId.PortalScreenshotEmpty );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            throw;
        }
        catch ( Exception error ) when ( error is DBusExceptionBase
                                            or PortalRequestException
                                            or TimeoutException
                                            or IOException
                                            or UnauthorizedAccessException
                                            or System.Net.Sockets.SocketException )
        {
            logger.LogWarning( error, "Portal screenshot failed." );

            return new( null, WorkerNoticeId.PortalCaptureFailed );
        }
    }

    private static MessageBuffer Screenshot( DBusConnection connection, string area, string token )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( ProtocolNames.OrgFreedesktopPortalDesktop, PathNames.OrgFreedesktopPortalDesktop,
            ProtocolNames.OrgFreedesktopPortalScreenshot, "Screenshot", ProtocolNames.SaSv );

        writer.WriteString( "" );
        writer.WriteDictionary(
            new Dictionary<string, VariantValue> { [ProtocolNames.HandleToken] = token, [LocalNames.Interactive] = area != LocalNames.Full } );

        return writer.CreateMessage( );
    }
}

file static class LocalNames
{
    internal const string Full = "full";

    internal const string Interactive = "interactive";

    internal const string Uri = "uri";
}
