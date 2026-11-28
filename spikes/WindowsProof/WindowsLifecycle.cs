using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof;

/// <summary>Session, sleep and display-power notifications as the preview's lifecycle signals. Lock is reported reliably here.</summary>
[SupportedOSPlatform( "windows" )]
internal sealed unsafe class WindowsLifecycleSource : IPreviewLifecycleSource
{
    private readonly MessageWindow _messages;

    private nint _displayNotification;

    private bool _sessionNotification;

    internal WindowsLifecycleSource( MessageWindow messages )
    {
        _messages = messages;
        _messages.SessionChanged += Session;
        _messages.PowerChanged += Power;
        _messages.DisplayStateChanged += Display;

        _sessionNotification = NativeMethods.RegisterSessionNotification( _messages.Handle, NativeMethods.NotifyForThisSession );
        if ( !_sessionNotification )
        {
            Console.Error.WriteLine( $"Windows lifecycle: session notifications failed (error {Marshal.GetLastPInvokeError( )})." );
        }

        var setting = NativeMethods.SessionDisplayStatus;
        _displayNotification = NativeMethods.RegisterPowerSettingNotification( _messages.Handle, &setting, NativeMethods.DeviceNotifyWindowHandle );
        if ( _displayNotification == 0 )
        {
            Console.Error.WriteLine( $"Windows lifecycle: display notifications failed (error {Marshal.GetLastPInvokeError( )})." );
        }
    }

    public event Action<PreviewLifecycleSignal>? Changed;

    public void Dispose( )
    {
        _messages.SessionChanged -= Session;
        _messages.PowerChanged -= Power;
        _messages.DisplayStateChanged -= Display;
        if ( _sessionNotification )
        {
            NativeMethods.UnregisterSessionNotification( _messages.Handle );
            _sessionNotification = false;
        }

        if ( _displayNotification != 0 )
        {
            NativeMethods.UnregisterPowerSettingNotification( _displayNotification );
            _displayNotification = 0;
        }
    }

    private void Session( int code ) => Raise( WindowsLifecycleSignals.FromSession( code ) );

    private void Power( int code ) => Raise( WindowsLifecycleSignals.FromPower( code ) );

    private void Display( int state ) => Raise( WindowsLifecycleSignals.FromDisplayState( state ) );

    private void Raise( PreviewLifecycleSignal? signal )
    {
        if ( signal is { } value )
        {
            Console.WriteLine( "Windows lifecycle: " + value );
            Changed?.Invoke( value );
        }
    }
}

/// <summary>The Windows codes the proof maps; any other code means nothing to the preview (wtsapi32.h, winuser.h).</summary>
internal static class WindowsLifecycleSignals
{
    internal static PreviewLifecycleSignal? FromSession( int code ) => code switch
    {
        SessionCodes.ConsoleConnect or SessionCodes.RemoteConnect or SessionCodes.Unlock => PreviewLifecycleSignal.SessionActive,
        SessionCodes.ConsoleDisconnect or SessionCodes.RemoteDisconnect or SessionCodes.Lock => PreviewLifecycleSignal.SessionInactive,
        _ => null
    };

    internal static PreviewLifecycleSignal? FromPower( int code ) => code switch
    {
        PowerCodes.Suspend => PreviewLifecycleSignal.MachineSleep,
        PowerCodes.ResumeAutomatic => PreviewLifecycleSignal.MachineWake,
        _ => null
    };

    internal static PreviewLifecycleSignal? FromDisplayState( int state ) => state switch
    {
        DisplayStates.Off => PreviewLifecycleSignal.DisplaysSleep,
        DisplayStates.On => PreviewLifecycleSignal.DisplaysWake,
        _ => null
    };

    internal static class SessionCodes
    {
        internal const int ConsoleConnect = 0x1;

        internal const int ConsoleDisconnect = 0x2;

        internal const int RemoteConnect = 0x3;

        internal const int RemoteDisconnect = 0x4;

        internal const int Lock = 0x7;

        internal const int Unlock = 0x8;
    }

    internal static class PowerCodes
    {
        internal const int Suspend = 0x4;

        internal const int ResumeAutomatic = 0x12;
    }

    internal static class DisplayStates
    {
        internal const int Off = 0;

        internal const int On = 1;
    }
}
