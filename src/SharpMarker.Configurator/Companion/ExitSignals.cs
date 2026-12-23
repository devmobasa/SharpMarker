using System.Runtime.InteropServices;
using Avalonia.Threading;
using SharpMarker.Foundation;

namespace SharpMarker.Configurator;

/// <summary>
/// The signals that end Settings from outside, as a logout, a service stop or a closed terminal sends them. Before the process ends as it
/// would have, its work on the way out runs on the UI thread, and the signal waits for it, though not for long.
/// </summary>
internal sealed class ExitSignals : IDisposable
{
    /// <summary>Shorter than the time a service manager or an owner gives a process between asking it to end and killing it.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds( 1.5 );

    private readonly PosixSignalRegistration[] _registrations;

    internal ExitSignals( Func<Task> beforeExit )
    {
        PosixSignal[] signals = [PosixSignal.SIGTERM, PosixSignal.SIGHUP, PosixSignal.SIGINT];
        _registrations = [.. signals.Select( signal => PosixSignalRegistration.Create( signal, _ => Finish( beforeExit ) ) )];
    }

    /// <summary>
    /// Runs <paramref name="beforeExit"/> on the UI thread and returns once it is done or the limit has passed, whichever comes first. A
    /// failure is reported and ends nothing early, as the process is ending already.
    /// </summary>
    internal static void Finish( Func<Task> beforeExit )
    {
        try
        {
            var work = Dispatcher.UIThread.InvokeAsync( beforeExit, DispatcherPriority.Send );
            ShutdownWait.For( work, Limit );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            Console.Error.WriteLine( "Settings could not finish before exit: " + error.Message );
        }
    }

    public void Dispose( )
    {
        foreach ( var registration in _registrations )
        {
            registration.Dispose( );
        }
    }
}
