using Microsoft.Extensions.Logging;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Shortcuts;
using ConfigTokens = global::SharpMarker.Config;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    /// <summary>The portal's global shortcuts while a daemon has them. Tests set it to shortcuts that never contact a portal.</summary>
    internal GlobalShortcuts? Shortcuts { get; set; }

    private (SessionLockWatch? Watch, bool Locked) _sessionLock;

    /// <summary>
    /// A daemon binds its global shortcuts through the desktop portal, which delivers a held key's press and release in order, and watches
    /// for session locks that end holds and block drawing presses until unlock.
    /// </summary>
    internal void StartShortcuts( )
    {
        // Without a desktop entry the portal refuses the application id. A command-line hold still ends when a lock takes the keyboard.
        // A package's entry on the XDG data path serves as well as the user's own.
        var entry = ConfigTokens.DesktopEntries.Find( _paths.DesktopEntry, _paths.DataDirectories );
        if ( !_daemonMode || entry is null )
        {
            if ( _daemonMode )
            {
                _logger.LogInformation(
                    "Hold-to-draw shortcuts need the desktop entry {Entry}: run wayscriber --install-desktop-entry, " + "then restart the daemon.",
                    _paths.DesktopEntry );
            }

            return;
        }

        Shortcuts = new( Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS ), entry,
            edge => _completions.Post( new ShortcutReceived( edge, _time.GetTimestamp( ) ) ),
            generation => _completions.Post( new ShortcutsLost( generation ) ), _logger, _host.LanguageText.Services,
            preferredTrigger: _host.Config.Daemon.ToggleShortcut );

        _sessionLock.Watch = new( locked => _completions.Post( new SessionLockChanged( locked ) ), _logger );
    }

    private void StopShortcuts( )
    {
        Shortcuts?.Dispose( );
        _sessionLock.Watch?.Dispose( );
        Shortcuts = null;
        _sessionLock = default;
    }

    /// <summary>An edge of an older generation, held back in the queue until a fresh session exists, never acts.</summary>
    private void Shortcut( OwnerResult result )
    {
        switch ( result )
        {
            case ShortcutReceived received:
                ReceiveShortcut( received );

                break;
            case ShortcutsLost lost:
                _showing.LoseDrawingShortcuts( lost.Generation );

                break;
            case SessionLockChanged changed:
                _sessionLock.Locked = changed.Locked;
                if ( changed.Locked )
                {
                    _showing.EndHold( );
                }

                break;
        }
    }

    private void ReceiveShortcut( ShortcutReceived received )
    {
        var edge = received.Edge;
        _receipts.Receive( ReceivedCommandSource.PortalShortcut, edge.Id );
        try
        {
            if ( edge.Generation == 0 || edge.Generation != Shortcuts?.Generation )
            {
                _receipts.RefuseReceipt( ReceivedCommandRefusal.ShortcutExpired );

                return;
            }

            Use( edge, received.Timestamp ?? _time.GetTimestamp( ) );
        }
        finally
        {
            _receipts.Receiving = 0;
        }
    }

    private void Use( ShortcutEdge edge, long timestamp )
    {
        switch ( edge.Id )
        {
            case SharpMarker.Config.ToggleShortcut.Id when edge.Pressed:
                _showing.Toggle( new( _time.GetTimestamp( ), ActivationToken: edge.ActivationToken ) );

                break;
            case LocalNames.DrawHold when !edge.Pressed || !_sessionLock.Locked:
                _showing.Draw( new( edge.Pressed ? DrawAction.Press : DrawAction.Release ) );

                break;
            case ServicesTokens.ProtocolNames.DrawToggle when !edge.Pressed || !_sessionLock.Locked:
                _showing.DrawToggle( edge.Pressed, edge.Generation, timestamp );

                break;
            case ServicesTokens.ProtocolNames.DrawStroke when edge.Pressed && !_sessionLock.Locked:
                _showing.Draw( new( DrawAction.Stroke ) );

                break;
            case ServicesTokens.ProtocolNames.TogglePassthrough when edge.Pressed:
                _receipts.ObserveCommandRefusal( SharpMarker.Config.CommandNames.TogglePassthrough );
                _showing.Passthrough( );

                break;
        }
    }
}

file static class LocalNames
{
    internal const string DrawHold = "draw-hold";
}
