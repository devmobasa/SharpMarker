using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Threading;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof;

/// <summary>
/// Global shortcuts through RegisterHotKey. Each registration has its own id; a message whose id is no longer registered means nothing.
/// Windows reports presses only, so each press starts a short poll that reports the release once any key of the chord is up.
/// </summary>
internal sealed class WindowsHotkeys : IDisposable
{
    private readonly Action? _stopListening;

    private readonly Func<int, uint, uint, int> _register;

    private readonly Func<int, int> _unregister;

    private readonly Func<int, bool> _isKeyDown;

    private readonly Action<Exception>? _releaseFailed;

    private readonly Dictionary<int, WindowsHotkey> _registered = new( );

    private int _lastId;

    [SupportedOSPlatform( "windows" )]
    internal WindowsHotkeys( MessageWindow messages )
        : this( ( id, modifiers, key ) => NativeMethods.RegisterHotKey( messages.Handle, id, modifiers, key ) ? 0 : Marshal.GetLastPInvokeError( ),
            id => NativeMethods.UnregisterHotKey( messages.Handle, id ) ? 0 : Marshal.GetLastPInvokeError( ), WindowsKeys.IsDown,
            error => Dispatcher.UIThread.Post( ( ) => messages.Faulted?.Invoke( error ) ) )
    {
        messages.HotKeyPressed += Deliver;
        _stopListening = ( ) => messages.HotKeyPressed -= Deliver;
    }

    internal WindowsHotkeys( Func<int, uint, uint, int> register, Func<int, int> unregister, Func<int, bool> isKeyDown,
        Action<Exception>? releaseFailed = null )
    {
        _register = register;
        _unregister = unregister;
        _isKeyDown = isKeyDown;
        _releaseFailed = releaseFailed;
    }

    internal IPreviewShortcutRegistration? TryRegister( PreviewShortcut gesture, Action pressed, out int status, Action? released )
    {
        if ( !gesture.IsValid )
        {
            throw new ArgumentException( "Use a letter with Control or Windows, optionally Shift and Alt.", nameof( gesture ) );
        }

        return Register( gesture, pressed, out status, released, temporary: false );
    }

    internal IPreviewShortcutRegistration? TryRegisterTemporaryF6( Action pressed, out int status ) =>
        Register( WindowsKeys.TemporaryF6, pressed, out status, released: null, temporary: true );

    private IPreviewShortcutRegistration? Register( PreviewShortcut gesture, Action pressed, out int status, Action? released, bool temporary )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var id = NextId( );
        var isChordDown = ( ) => WindowsKeys.IsChordDown( gesture, _isKeyDown );
        var alreadyDown = temporary && isChordDown( );
        status = _register( id, WindowsKeys.Modifiers( gesture ), WindowsKeys.VirtualKey( gesture ) );
        if ( status != 0 )
        {
            Console.Error.WriteLine( $"Global {gesture.WindowsDisplay}: RegisterHotKey failed (error {status})." );

            return null;
        }

        var shortcut = new WindowsHotkey( pressed, released, isChordDown, ( ) => Retire( id, temporary ), alreadyDown );
        _registered.Add( id, shortcut );

        return shortcut;
    }

    public void Dispose( )
    {
        _stopListening?.Invoke( );
        foreach ( var shortcut in _registered.Values.ToArray( ) )
        {
            shortcut.Dispose( );
        }
    }

    internal void Deliver( int id )
    {
        if ( _registered.TryGetValue( id, out var shortcut ) )
        {
            shortcut.Pressed( );
        }
    }

    private void Retire( int id, bool temporary )
    {
        _registered.Remove( id );
        var status = _unregister( id );
        if ( status != 0 && status != HotkeyNotRegistered )
        {
            Console.Error.WriteLine( $"UnregisterHotKey failed (error {status})." );
            if ( temporary )
            {
                // Exit if Windows cannot confirm it released an exclusive F6 registration.
                _releaseFailed?.Invoke( new Win32Exception( status, $"Could not release F6 (Windows error {status})." ) );
            }
        }
    }

    private const int HotkeyNotRegistered = 1419;

    private int NextId( )
    {
        _lastId++;
        if ( _lastId > LastApplicationId )
        {
            throw new InvalidOperationException( "No hotkey ids remain for this run." );
        }

        return _lastId;
    }

    // RegisterHotKey reserves 0xC000–0xFFFF for shared DLLs; applications use 0x0000–0xBFFF.
    private const int LastApplicationId = 0xBFFF;
}

/// <summary>
/// One registered chord. Every native press first posts a release, which clears the shared delivery's latch (MOD_NOREPEAT means the
/// keys went up since the last press). A toggle needs nothing more; a hold also follows its phase, whose poll reports the release.
/// </summary>
internal sealed class WindowsHotkey : IPreviewShortcutRegistration
{
    private readonly PreviewShortcutDelivery _delivery;

    private readonly bool _holds;

    private readonly Func<bool> _isChordDown;

    private readonly Action _retire;

    private HotkeyPhase _phase = new HotkeyPhase.Idle( 0 );

    private DispatcherTimer? _releasePoll;

    private bool _awaitingInitialRelease;

    internal WindowsHotkey( Action pressed, Action? released, Func<bool> isChordDown, Action retire, bool alreadyDown = false )
    {
        _delivery = new( pressed, action => Dispatcher.UIThread.Post( action, DispatcherPriority.Input ), released );
        _holds = released is not null;
        _isChordDown = isChordDown;
        _retire = retire;
        if ( alreadyDown )
        {
            _awaitingInitialRelease = true;
            StartReleasePoll( PollCurrent );
        }
    }

    internal void Pressed( )
    {
        if ( _awaitingInitialRelease )
        {
            return;
        }

        if ( _holds )
        {
            Change( new HotkeyChange.Pressed( _isChordDown( ) ) );

            return;
        }

        if ( _phase is not HotkeyPhase.Retired )
        {
            Post( HotkeyPosts.ReleasePress );
        }
    }

    /// <summary>Polls the held chord or the key that was already down when F6 was registered.</summary>
    internal void PollCurrent( )
    {
        if ( _phase is HotkeyPhase.Watching watching )
        {
            Poll( watching.Generation );
        }
        else if ( _awaitingInitialRelease && !_isChordDown( ) )
        {
            _awaitingInitialRelease = false;
            StopReleasePoll( );
        }
    }

    public void ResetHeld( ) => _delivery.Reset( );

    public void ResetForLifecycle( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        _delivery.ResetForLifecycle( _isChordDown( ) );
        if ( !_awaitingInitialRelease )
        {
            Change( new HotkeyChange.LifecycleReset( ) );
        }
    }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _phase is HotkeyPhase.Retired )
        {
            return;
        }

        _awaitingInitialRelease = false;
        Change( new HotkeyChange.Retired( ) );
        _delivery.Dispose( );
        _retire( );
    }

    private void Poll( long generation ) => Change( new HotkeyChange.Polled( generation, _isChordDown( ) ) );

    private void Change( HotkeyChange change )
    {
        var previous = _phase;
        var (next, posts) = HotkeyPhase.After( previous, change );
        _phase = next;
        Post( posts );
        FollowPoll( previous, next );
    }

    private void Post( HotkeyPosts posts )
    {
        foreach ( var pressed in PostOrder( posts ) )
        {
            _delivery.Post( pressed );
        }
    }

    /// <summary>A watched hold gets a poll of its own generation; any other phase has none.</summary>
    private void FollowPoll( HotkeyPhase previous, HotkeyPhase next )
    {
        if ( next is HotkeyPhase.Watching watching )
        {
            if ( previous is not HotkeyPhase.Watching { } old || old.Generation != watching.Generation )
            {
                StartReleasePoll( ( ) => Poll( watching.Generation ) );
            }

            return;
        }

        StopReleasePoll( );
    }

    private void StartReleasePoll( Action poll )
    {
        StopReleasePoll( );
        _releasePoll = new DispatcherTimer( TimeSpan.FromMilliseconds( ReleasePollMilliseconds ), DispatcherPriority.Input, ( _, _ ) => poll( ) );
        _releasePoll.Start( );
    }

    private void StopReleasePoll( )
    {
        _releasePoll?.Stop( );
        _releasePoll = null;
    }

    private static bool[] PostOrder( HotkeyPosts posts ) => posts switch
    {
        HotkeyPosts.Release => [false],
        HotkeyPosts.ReleasePress => [false, true],
        HotkeyPosts.ReleasePressRelease => [false, true, false],
        _ => []
    };

    private const int ReleasePollMilliseconds = 16;
}
