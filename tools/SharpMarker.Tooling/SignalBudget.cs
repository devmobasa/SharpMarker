using System.Runtime.InteropServices;

namespace SharpMarker.Tooling;

/// <summary>First signal starts cooperative cleanup; repeated signals cannot skip release and restoration.</summary>
public sealed class SignalBudget : IDisposable
{
    private static int _interruptExitCode;

    private readonly PosixSignalRegistration[] _registrations;

    private readonly CancellationTokenSource _source;

    public SignalBudget( TimeSpan timeout, CancellationToken cancellation = default )
    {
        if ( timeout <= TimeSpan.Zero )
        {
            throw new ArgumentOutOfRangeException( nameof( timeout ) );
        }

        _source = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        _source.CancelAfter( timeout );
        _registrations = new[] { PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP }
            .Select( signal => PosixSignalRegistration.Create( signal, context =>
            {
                context.Cancel = true;
                Interlocked.CompareExchange( ref _interruptExitCode, signal switch
                {
                    PosixSignal.SIGHUP => 129,
                    PosixSignal.SIGINT => 130,
                    PosixSignal.SIGTERM => 143,
                    _ => 1
                }, 0 );

                _source.Cancel( );
            } ) )
            .ToArray( );
    }

    public CancellationToken Token => _source.Token;

    public static int InterruptedExitCode => Volatile.Read( ref _interruptExitCode ) is var code && code != 0 ? code : 1;

    public void Dispose( )
    {
        foreach ( var registration in _registrations )
        {
            registration.Dispose( );
        }

        _source.Dispose( );
    }
}
