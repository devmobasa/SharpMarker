namespace SharpMarker.Config;

public sealed class AppPaths
{
    public string ServiceUnit { get; }

    public string DesktopEntry { get; }

    public string StateDirectory { get; }

    public string Config { get; }

    public string Ui => Path.Combine( StateDirectory, PathNames.UiJson );

    public string CaptureRecents => Path.Combine( StateDirectory, PathNames.CaptureRecentsJson );

    public string PaletteRecents => Path.Combine( StateDirectory, PathNames.PaletteRecentsJson );

    public string DefaultSession => Path.Combine( StateDirectory, LocalNames.DefaultWayscriber );

    /// <summary>The recent-session list, under a name of its own, never Wayscriber 0.9's <c>sessions.json</c>.</summary>
    public string Catalogue => Path.Combine( StateDirectory, PathNames.RecentSessionsJson );

    public string Onboarding => Path.Combine( StateDirectory, PathNames.OnboardingJson );

    public string Styles => Path.Combine( StateDirectory, PathNames.StylesJson );

    /// <summary>Where the log is written while file logging is on and no <c>--log-file</c> names another file.</summary>
    public string Log => Path.Combine( StateDirectory, PathNames.WayscriberLog );

    public string UpdateCheckRecord => Path.Combine( StateDirectory, PathNames.UpdateCheck );

    public string SessionsDirectory { get; }

    /// <summary>
    /// The XDG data directories a package installs its desktop entry in. The current user's profile reads `XDG_DATA_DIRS`; a profile made for
    /// given folders, as tests and hosts make them, looks in none unless it is given some, so a package on the machine never changes it.
    /// </summary>
    public IReadOnlyList<string> DataDirectories { get; }

    /// <summary>An explicit host profile. Every store stays under this root, without XDG or home-directory fallback.</summary>
    public static AppPaths ForProfile( string directory ) => new( new DirectoryInfo( directory ) );

    private AppPaths( DirectoryInfo directory )
    {
        StateDirectory = directory.FullName;
        Config = Path.Combine( StateDirectory, PathNames.ConfigJson );
        SessionsDirectory = Path.Combine( StateDirectory, PathNames.Sessions );
        ServiceUnit = Path.Combine( StateDirectory, PathNames.WayscriberService );
        DesktopEntry = Path.Combine( StateDirectory, PathNames.WayscriberDesktop );
        DataDirectories = [];
    }

    public AppPaths( string? stateHome = null, string? configHome = null, string? home = null, string? dataHome = null,
        IReadOnlyList<string>? dataDirectories = null )
    {
        DataDirectories = dataDirectories ?? CurrentDataDirectories( stateHome, configHome, home, dataHome );

        home ??= Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );
        stateHome ??= Environment.GetEnvironmentVariable( EnvironmentNames.XDGSTATEHOME );
        configHome ??= Environment.GetEnvironmentVariable( EnvironmentNames.XDGCONFIGHOME );
        dataHome ??= Environment.GetEnvironmentVariable( EnvironmentNames.XDGDATAHOME );
        StateDirectory =
            Path.Combine(
                string.IsNullOrWhiteSpace( stateHome ) || !Path.IsPathRooted( stateHome ) ? Path.Combine( home, PathNames.Local, LocalNames.State ) : stateHome,
                PathNames.Wayscriber );

        Config = Path.Combine(
            string.IsNullOrWhiteSpace( configHome ) || !Path.IsPathRooted( configHome ) ? Path.Combine( home, LocalNames.Config ) : configHome,
            PathNames.Wayscriber, PathNames.ConfigJson );

        ServiceUnit = Path.Combine( Path.GetDirectoryName( Path.GetDirectoryName( Config ) )!, LocalNames.Systemd, LocalNames.User,
            PathNames.WayscriberService );

        SessionsDirectory =
            Path.Combine(
                string.IsNullOrWhiteSpace( dataHome ) || !Path.IsPathRooted( dataHome ) ? Path.Combine( home, PathNames.Local, LocalNames.Share ) : dataHome,
                PathNames.Wayscriber, PathNames.Sessions );

        DesktopEntry = Path.Combine( Path.GetDirectoryName( Path.GetDirectoryName( SessionsDirectory ) )!, LocalNames.Applications,
            PathNames.WayscriberDesktop );
    }

    /// <summary>The data path of the current user's profile; none for a profile made for given folders.</summary>
    private static IReadOnlyList<string> CurrentDataDirectories( string? stateHome, string? configHome, string? home, string? dataHome )
    {
        if ( stateHome is not null || configHome is not null || home is not null || dataHome is not null )
        {
            return [];
        }

        return DesktopEntries.DataDirectories( Environment.GetEnvironmentVariable( EnvironmentNames.XDGDATADIRS ) );
    }
}

file static class LocalNames
{
    internal const string Applications = "applications";

    internal const string Config = ".config";

    internal const string DefaultWayscriber = "default.wayscriber";

    internal const string Share = "share";

    internal const string State = "state";

    internal const string Systemd = "systemd";

    internal const string User = "user";
}
