using System.Diagnostics;
using Wayscriber.Services;

namespace Wayscriber.App;

/// <summary>
/// Takes the state profile for a launch. When another instance holds it, <c>--active</c> asks that one to show. A daemon asks it to give the
/// profile up, which an instance does only after the compositor it was started in has ended.
/// </summary>
internal static class ProfileLaunch
{
    /// <summary>How long a daemon that gave the profile up has to save and exit; its shutdown takes at most 30 seconds.</summary>
    private static readonly TimeSpan HandoverBudget = TimeSpan.FromSeconds( 45 );

    /// <returns>The profile; null when a running instance shows the overlay instead.</returns>
    /// <exception cref="DaemonAlreadyRunningException">Another instance keeps the profile.</exception>
    internal static DaemonInstance? Acquire( LaunchOptions options, string stateDirectory, Action? waiting )
    {
        try
        {
            return AcquireOrActivate( options, stateDirectory, waiting );
        }
        catch ( DaemonAlreadyRunningException ) when ( options.Daemon )
        {
            var instance = TakeOver( stateDirectory );
            if ( instance is null )
            {
                throw;
            }

            return instance;
        }
    }

    private static DaemonInstance? AcquireOrActivate( LaunchOptions options, string stateDirectory, Action? waiting )
    {
        if ( !options.HasRuntimeOverrides && options.Language is null )
        {
            if ( options.Daemon && !options.Active )
            {
                var probe = DaemonInstance.TryAcquireLeaseOnce( stateDirectory );
                if ( probe is not null )
                {
                    return probe;
                }

                // Hand control straight to TakeOver instead of sleeping for the lock retry budget before sending Yield.
                throw new DaemonAlreadyRunningException( "A Wayscriber instance is already running in this state profile." );
            }

            return DaemonInstance.AcquireLeaseOrActivate( stateDirectory, options.Active, waiting );
        }

        var instance = DaemonInstance.TryAcquireLease( stateDirectory );
        if ( instance is null )
        {
            var message = CliText.For( options.Language ).Captions[CliCaption.LaunchOverridesRunning];

            throw new DaemonAlreadyRunningException( message ) { HasLaunchOverrides = true };
        }

        return instance;
    }

    private static DaemonInstance? TakeOver( string stateDirectory )
    {
        try
        {
            DaemonInstance.RequestControl( stateDirectory, DaemonControl.Yield );
        }
        catch ( InvalidOperationException )
        {
            // It keeps the profile, or it is from a version that does not know the request.
            return null;
        }

        // The old daemon holds the profile until its process has saved and ended. Each attempt waits a little for the lock.
        var started = Stopwatch.GetTimestamp( );
        while ( Stopwatch.GetElapsedTime( started ) < HandoverBudget )
        {
            if ( DaemonInstance.TryAcquireLease( stateDirectory ) is { } instance )
            {
                return instance;
            }
        }

        return null;
    }
}
