using System.Runtime.InteropServices;

namespace SharpMarker.Services;

/// <summary>Signals publish immutable messages; the owner decides debounce, visibility and saving.</summary>
public static class DaemonSignals
{
    public static IDisposable RegisterActivation( string name, Action activate )
    {
        var normalized = name
            .Trim( )
            .ToUpperInvariant( );

        var number = normalized switch
        {
            LocalNames.SIGUSR1 or LocalNames.USR1 => 10,
            LocalNames.SIGUSR2 or LocalNames.USR2 => 12,
            _ => int.TryParse( normalized.StartsWith( "SIG", StringComparison.Ordinal ) ? normalized[3..] : normalized, out var value ) ? value : 0
        };

        // 1, 2 and 15 ask the application to stop; 9 and 19 cannot be caught.
        if ( number is <= 0 or 1 or 2 or 9 or 15 or 19 )
        {
            throw new ArgumentException( "Activation must be a catchable signal other than SIGHUP/SIGINT/SIGTERM." );
        }

        return PosixSignalRegistration.Create( ( PosixSignal ) number, context =>
        {
            context.Cancel = true;
            activate( );
        } );
    }
}

file static class LocalNames
{
    internal const string SIGUSR1 = "SIGUSR1";

    internal const string SIGUSR2 = "SIGUSR2";

    internal const string USR1 = "USR1";

    internal const string USR2 = "USR2";
}
