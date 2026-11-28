using SharpMarker.Services.Integration;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal SetupAction? Setup { get; init; }

    internal bool NoEnable { get; init; }

    private LaunchOptions WithSetupFlag( string name )
    {
        if ( name == CliOptions.NoEnable )
        {
            return this with { NoEnable = true };
        }

        if ( Setup is not null )
        {
            throw new ArgumentException( "Use only one integration setup action." );
        }

        return this with
        {
            Setup = name switch
            {
                CliOptions.InstallService => SetupAction.InstallService,
                CliOptions.RemoveService => SetupAction.RemoveService,
                CliOptions.InstallDesktopEntry => SetupAction.InstallDesktopEntry,
                CliOptions.RemoveDesktopEntry => SetupAction.RemoveDesktopEntry,
                CliOptions.ServiceStatus => SetupAction.Status,
                _ => throw new ArgumentOutOfRangeException( nameof( name ) )
            }
        };
    }

    private void ValidateSetupOptions( )
    {
        if ( NoEnable && Setup != SetupAction.InstallService )
        {
            throw new ArgumentException( "--no-enable requires --install-service." );
        }

        if ( Setup is not null &&
             (Active ||
              Daemon ||
              Mode is not null ||
              Session is not null ||
              Config is not null ||
              LogFile is not null ||
              Verbose ||
              Control is not null ||
              PrintConfig ||
              About ||
              Version ||
              Help ||
              Frozen ||
              HasRuntimeOverrides ||
              SessionAction is not null) )
        {
            throw new ArgumentException( "Integration setup actions cannot be combined with other actions or launch options." );
        }
    }
}
