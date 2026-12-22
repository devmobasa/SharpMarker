using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Services.Portals;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Shortcuts;

public sealed partial class GlobalShortcuts
{
    private const string ShortcutsResult = "shortcuts";

    private const string TriggerDescriptionName = "trigger_description";

    /// <summary>Makes each write of <see cref="ToggleState"/> one step with the check of the generation it belongs to.</summary>
    private readonly Lock _toggleGate = new( );

    /// <summary>
    /// The session generation whose portal replies may describe the toggle shortcut: claimed as it starts, retired as it ends, so a reply
    /// that raced its end on another thread never lands over the state its end left; zero while none may.
    /// </summary>
    private long _toggleGeneration;

    /// <summary>The log already says that this desktop has no global shortcuts; a bound session clears it.</summary>
    private bool _unavailable;

    private ToggleShortcutState ReadToggle( PortalResponse response )
    {
        if ( !response.Results.TryGetValue( ShortcutsResult, out var shortcuts ) )
        {
            return new( false, _preferredTrigger, null );
        }

        for ( var index = 0; index < shortcuts.Count; index++ )
        {
            if ( shortcuts.GetItem( index ).GetItem( 0 ).GetString( ) == ToggleShortcut.Id )
            {
                var options = shortcuts.GetItem( index ).GetItem( 1 ).GetDictionary<string, VariantValue>( );

                return DescribeToggle( true, ReadTrigger( options ) );
            }
        }

        return new( false, _preferredTrigger, null );
    }

    private ToggleShortcutState DescribeToggle( bool registered, string? trigger ) =>
        new( registered && !string.IsNullOrWhiteSpace( trigger ), _preferredTrigger, null )
        {
            Registered = registered,
            TriggerDescription = trigger
        };

    /// <summary>Why the shortcuts are not bound. A portal may refuse an application whose name it could not be told, so that is said too.</summary>
    private string Describe( Exception error ) =>
        _unnamed && error is PortalRequestException ? $"{error.Message} {_text.PortalTakesNoName}" : error.Message;

    /// <summary>The state <paramref name="generation"/> found, unless that generation has ended or a newer one has started.</summary>
    private void SetToggle( long generation, ToggleShortcutState state )
    {
        lock ( _toggleGate )
        {
            if ( _toggleGeneration == generation )
            {
                ToggleState = state;
            }
        }
    }

    /// <summary>One missing interface or portal is one line in the log, however often the portal restarts without it.</summary>
    private void ReportUnavailable( long generation, DBusErrorReplyException error )
    {
        SetToggle( generation, new( false, _preferredTrigger, error.Message ) );
        if ( !_unavailable )
        {
            _logger.LogInformation( "This desktop has no global shortcuts: {Reason}; waiting for its portal to change.", error.Message );
        }

        _unavailable = true;
    }

    private void ClaimToggle( long generation )
    {
        lock ( _toggleGate )
        {
            _toggleGeneration = generation;
        }
    }

    private void RetireToggle( long generation )
    {
        lock ( _toggleGate )
        {
            if ( _toggleGeneration == generation )
            {
                _toggleGeneration = 0;
            }
        }
    }

    /// <summary>
    /// A generation that was current ends: the toggle is unbound, whatever retired it first, and nothing it still reports lands. No newer
    /// generation can have started, as one starts only once this one is over.
    /// </summary>
    private void EndToggle( long generation )
    {
        RetireToggle( generation );
        lock ( _toggleGate )
        {
            ToggleState = new( false, _preferredTrigger, null );
        }
    }

    private static string? ReadTrigger( Dictionary<string, VariantValue> options )
    {
        options.TryGetValue( TriggerDescriptionName, out var description );

        return description.Type == VariantValueType.String ? description.GetString( ) : null;
    }

    private ValueTask<IDisposable> WatchShortcutChanges( DBusConnection connection, Func<string?> session, long generation ) => connection
        .WatchSignalAsync<(string Session, bool Registered, string? Trigger)>( Portal, PortalPath, Interface, "ShortcutsChanged",
            static ( message, _ ) => ReadShortcutChange( message ), notification =>
            {
                if ( notification.HasValue && notification.Value.Registered && notification.Value.Session == session( ) && Generation == generation )
                {
                    SetToggle( generation, DescribeToggle( notification.Value.Registered, notification.Value.Trigger ) );
                }
            }, ObserverFlags.None, emitOnCapturedContext: false );

    private static (string Session, bool Registered, string? Trigger) ReadShortcutChange( Message message )
    {
        var reader = message.GetBodyReader( );
        var session = reader.ReadObjectPathAsString( );
        var array = reader.ReadArrayStart( DBusType.Struct );
        var registered = false;
        string? trigger = null;
        while ( reader.HasNext( array ) )
        {
            reader.AlignStruct( );
            var id = reader.ReadString( );
            var options = reader.ReadDictionaryOfStringToVariantValue( );
            if ( id == ToggleShortcut.Id )
            {
                registered = true;
                trigger = ReadTrigger( options );
            }
        }

        return (session, registered, trigger);
    }

    private static string? ActivationToken( Dictionary<string, VariantValue> options )
    {
        foreach ( var name in TokenKeys )
        {
            if ( options.TryGetValue( name, out var value ) && value.Type == VariantValueType.String )
            {
                return value.GetString( );
            }
        }

        return null;
    }

    private static readonly string[] TokenKeys = ["activation_token", "activation-token", "activationToken", "startup_id", "desktop-startup-id"];
}
