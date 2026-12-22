using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Portals;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

/// <summary>The portal supplies its own picking UI and coordinate transforms.</summary>
internal sealed class PortalColorPicker( ILogger logger, TimeProvider time, string? bus )
{
    private static readonly OperationFailure Unavailable = new( WorkerNoticeId.ScreenColorUnavailable );

    /// <summary>The colour the person picked, a notice when they cancelled, or a failure. Only opening the picker has a time limit.</summary>
    internal async Task<OperationCompletion<Rgba>> PickAsync( CancellationToken stop )
    {
        var address = bus ?? Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS );
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return Unavailable;
        }

        using var connection = new DBusConnection( address );
        using var pending = new PortalRequest( connection, logger, time );
        try
        {
            var response = await pending
                .RunAsync( token => Pick( connection, token ), TimeSpan.FromSeconds( 10 ), stop, waitForUser: true )
                .ConfigureAwait( false );

            if ( response.Code == LocalNames.CancelledResponse )
            {
                return OperationCompletion<Rgba>.Noted( WorkerNoticeId.OperationCanceled );
            }

            return Read( response ) is { } picked ? picked : Unavailable;
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            throw;
        }
        catch ( Exception error ) when ( error is DBusExceptionBase
                                            or PortalRequestException
                                            or TimeoutException
                                            or IOException
                                            or System.Net.Sockets.SocketException )
        {
            logger.LogWarning( error, "Portal color picking failed." );

            return Unavailable;
        }
    }

    private static Rgba? Read( PortalResponse response )
    {
        if ( response.Code != 0 ||
             !response.Results.TryGetValue( LocalNames.Color, out var color ) ||
             color.Type != VariantValueType.Struct ||
             color.Count != 3 )
        {
            return null;
        }

        var values = Enumerable
            .Range( 0, 3 )
            .Select( index => color.GetItem( index ) )
            .ToArray( );

        if ( values.Any( value => value.Type != VariantValueType.Double ) )
        {
            return null;
        }

        var rgb = values
            .Select( value => value.GetDouble( ) )
            .ToArray( );

        return rgb.Any( value => !double.IsFinite( value ) || value < 0 || value > 1 )
            ? null
            : new Rgba( Channel( rgb[0] ), Channel( rgb[1] ), Channel( rgb[2] ) );
    }

    private static byte Channel( double value ) => ( byte ) Math.Round( value * 255, MidpointRounding.AwayFromZero );

    private static MessageBuffer Pick( DBusConnection connection, string token )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( ProtocolNames.OrgFreedesktopPortalDesktop, PathNames.OrgFreedesktopPortalDesktop,
            ProtocolNames.OrgFreedesktopPortalScreenshot, "PickColor", ProtocolNames.SaSv );

        writer.WriteString( "" );
        writer.WriteDictionary( new Dictionary<string, VariantValue> { [ProtocolNames.HandleToken] = token } );

        return writer.CreateMessage( );
    }
}

file static class LocalNames
{
    /// <summary>The portal's response code for a request the person cancelled.</summary>
    internal const uint CancelledResponse = 1;

    internal const string Color = "color";
}
