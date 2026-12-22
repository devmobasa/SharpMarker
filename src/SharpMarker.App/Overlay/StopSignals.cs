using System.Runtime.InteropServices;

namespace SharpMarker.App;

/// <summary>
/// The signals that ask the application to stop. Each asks for the ordinary shutdown, which saves the session, instead of ending the process.
/// </summary>
internal sealed class StopSignals : IDisposable
{
    private readonly PosixSignalRegistration[] _registrations;

    internal StopSignals( Action stop )
    {
        // A terminal that closes hangs up the programs it started; nohup's ignored signal stays ignored.
        _registrations = [Register( PosixSignal.SIGINT, stop ), Register( PosixSignal.SIGTERM, stop ), Register( PosixSignal.SIGHUP, stop )];
    }

    private static PosixSignalRegistration Register( PosixSignal signal, Action stop ) => PosixSignalRegistration.Create( signal, context =>
    {
        context.Cancel = true;
        stop( );
    } );

    public void Dispose( )
    {
        foreach ( var registration in _registrations )
        {
            registration.Dispose( );
        }
    }
}
