using System.Collections.Immutable;
using Tmds.DBus.Protocol;
using static SharpMarker.Services.ObservedTasks;

namespace SharpMarker.Services.Portals;

/// <summary>
/// The session bus as Wayscriber finds it: the version property of each desktop portal interface it calls, and whether a tray host owns
/// its bus name. Only properties and name owners are read; no portal request is made. A bus that cannot be asked gives its error's message
/// instead of an answer.
/// </summary>
internal static class BusProbes
{
    /// <summary>Each portal interface Wayscriber calls, in the order the doctor lists them.</summary>
    internal static readonly ImmutableArray<string> PortalInterfaces =
    [
        ProtocolNames.OrgFreedesktopPortalScreenshot,
        DoctorNames.FileChooser,
        DoctorNames.OpenUri,
        DoctorNames.GlobalShortcuts
    ];

    /// <summary>
    /// Each of <see cref="PortalInterfaces"/> with its version, asked all at once, with none for an interface the portal does not offer; or
    /// no interfaces and why the bus or its portal service could not be asked.
    /// </summary>
    internal static async Task<(ImmutableArray<(string Interface, uint? Version)> Interfaces, string? Failure)> PortalVersionsAsync( string address,
        CancellationToken stop )
    {
        using var connection = new DBusConnection( address );
        try
        {
            await ConnectAsync( connection, stop )
                .ConfigureAwait( false );

            var interfaces = await Task
                .WhenAll( PortalInterfaces.Select( name => PortalAsync( connection, name, stop ) ) )
                .ConfigureAwait( false );

            return ([.. interfaces], null);
        }
        catch ( Exception error ) when ( error is DBusExceptionBase or IOException or InvalidOperationException or ArgumentException )
        {
            return ([], error.Message);
        }
    }

    /// <summary>Whether a StatusNotifierWatcher owns its bus name; or none, and why the bus could not be asked.</summary>
    internal static async Task<(bool? HostPresent, string? Failure)> TrayHostAsync( string address, CancellationToken stop )
    {
        using var connection = new DBusConnection( address );
        try
        {
            await ConnectAsync( connection, stop )
                .ConfigureAwait( false );

            var present = await Observe( connection.CallMethodAsync( NameHasOwner( connection ), static ( message, _ ) => message
                    .GetBodyReader( )
                    .ReadBool( ) ) )
                .WaitAsync( stop )
                .ConfigureAwait( false );

            return (present, null);
        }
        catch ( Exception error ) when ( error is DBusExceptionBase or IOException or InvalidOperationException or ArgumentException )
        {
            return (null, error.Message);
        }
    }

    private static Task ConnectAsync( DBusConnection connection, CancellationToken stop ) => Observe( connection
            .ConnectAsync( )
            .AsTask( ) )
        .WaitAsync( stop );

    /// <summary>
    /// A portal without the interface answers with an error, and so does a portal backend that leaves it out; both mean missing. A bus with no
    /// portal service at all fails the whole probe.
    /// </summary>
    private static async Task<(string Interface, uint? Version)> PortalAsync( DBusConnection connection, string name, CancellationToken stop )
    {
        try
        {
            var version = await Observe( connection.CallMethodAsync( VersionCall( connection, name ), static ( message, _ ) => message
                    .GetBodyReader( )
                    .ReadVariantValue( )
                    .GetUInt32( ) ) )
                .WaitAsync( stop )
                .ConfigureAwait( false );

            return (name, version);
        }
        catch ( DBusErrorReplyException error ) when ( error.ErrorName != DoctorNames.ServiceUnknown )
        {
            return (name, null);
        }
    }

    private static MessageBuffer VersionCall( DBusConnection connection, string name )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( ProtocolNames.OrgFreedesktopPortalDesktop, DoctorNames.PortalPath, ProtocolNames.OrgFreedesktopDBusProperties, "Get",
            DoctorNames.TwoStrings );

        writer.WriteString( name );
        writer.WriteString( DoctorNames.VersionProperty );

        return writer.CreateMessage( );
    }

    private static MessageBuffer NameHasOwner( DBusConnection connection )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( DoctorNames.Bus, PathNames.OrgFreedesktopDBus, DoctorNames.Bus, "NameHasOwner", ProtocolNames.S );
        writer.WriteString( DoctorNames.StatusNotifierWatcher );

        return writer.CreateMessage( );
    }
}
