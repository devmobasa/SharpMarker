using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Shortcuts;

/// <summary>The bus signals a session listens to: the edges of its shortcuts and the owners of the portal's names.</summary>
public sealed partial class GlobalShortcuts
{
    /// <summary>
    /// A portal that loses or changes its owner ends the session; one that merely starts completes <paramref name="started"/>, which only a
    /// session that found no portal waits for.
    /// </summary>
    private async Task<IDisposable> WatchOwners( DBusConnection connection, long generation, TaskCompletionSource ended, TaskCompletionSource started ) =>
        await connection
            .WatchSignalAsync<(string Name, string Old, string New)>( Bus, PathNames.OrgFreedesktopDBus, Bus, "NameOwnerChanged",
                static ( message, _ ) => ReadOwnerChange( message ), change =>
                {
                    if ( !change.HasValue || IsPortalLost( change.Value.Name, change.Value.Old ) )
                    {
                        Invalidate( generation, ended );
                    }
                    else if ( change.Value.Name == Portal )
                    {
                        started.TrySetResult( );
                    }
                }, ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed, emitOnCapturedContext: false )
            .ConfigureAwait( false );

    private static bool IsPortalLost( string name, string old ) =>
        old.Length > 0 && (name == Portal || name.StartsWith( BackendPrefix, StringComparison.Ordinal ));

    private async Task<IDisposable> WatchEdge( DBusConnection connection, string member, bool pressed, Func<string?> session, long generation,
        TaskCompletionSource ended ) => await connection
        .WatchSignalAsync<(string Session, string Id, string? Token)>( Portal, PortalPath, Interface, member,
            static ( message, _ ) => ReadEdge( message ), notification =>
        {
            if ( !notification.HasValue )
            {
                Invalidate( generation, ended );
            }
            else if ( notification.Value.Session == session( ) && Volatile.Read( ref _current ) == generation )
            {
                _edge( new( notification.Value.Id, pressed, generation, notification.Value.Token ) );
            }
        }, ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed, emitOnCapturedContext: false )
        .ConfigureAwait( false );

    private static (string Session, string Id, string? Token) ReadEdge( Message message )
    {
        var reader = message.GetBodyReader( );

        var session = reader.ReadObjectPathAsString( );
        var id = reader.ReadString( );
        reader.ReadUInt64( );
        var options = reader.ReadDictionaryOfStringToVariantValue( );
        var token = ActivationToken( options );

        return (session, id, token);
    }

    private static (string Name, string Old, string New) ReadOwnerChange( Message message )
    {
        var reader = message.GetBodyReader( );

        return (reader.ReadString( ), reader.ReadString( ), reader.ReadString( ));
    }
}
