using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>A fresh HOME/XDG profile never inherits the host bus, display or application data.</summary>
public sealed class IsolatedProfile : IDisposable
{
    private bool _disposed;

    public IsolatedProfile( IReadOnlyDictionary<string, string> inherited )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Wayland harness profiles require Linux." );
        }

        // Hyprland appends a long instance signature and socket name within Unix's 108-byte address limit.
        Root = Directory.CreateTempSubdirectory( LocalNames.Sm ).FullName;

        File.SetUnixFileMode( Root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        Environment = new( StringComparer.Ordinal )
        {
            [PropertyNames.PATH] = inherited.GetValueOrDefault( PropertyNames.PATH, "/usr/bin:/bin" ),
            [LocalNames.LANG] = LocalNames.CUTF8,
            [LocalNames.USER] = inherited.GetValueOrDefault( LocalNames.USER, "user" ),
            [LocalNames.XDGSESSIONTYPE] = "wayland",
            [LocalNames.XDGCURRENTDESKTOP] = "Hyprland"
        };

        foreach ( var (key, name) in new[]
                 {
                     ("HOME", "home"), (EnvironmentNames.XDGRUNTIMEDIR, "rt"), (ConfigTokens.EnvironmentNames.XDGCONFIGHOME, "config"),
                     (ConfigTokens.EnvironmentNames.XDGDATAHOME, "data"), (ConfigTokens.EnvironmentNames.XDGSTATEHOME, "state"),
                     (EnvironmentNames.XDGCACHEHOME, "cache"), ("TMPDIR", "tmp")
                 } )
        {
            var path = Path.Combine( Root, name );
            Directory.CreateDirectory( path );
            File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            Environment[key] = path;
        }

        MarkToured( Environment[ConfigTokens.EnvironmentNames.XDGSTATEHOME] );
    }

    /// <summary>
    /// Marks a profile's first-run tour done and its tips acknowledged, so a proof of another feature never meets the tour card or a tip;
    /// a proof of the tour removes the file.
    /// </summary>
    public static void MarkToured( string stateHome )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Wayland harness profiles require Linux." );
        }

        var directory = Path.Combine( stateHome, ConfigTokens.PathNames.Wayscriber );
        Directory.CreateDirectory( directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        File.WriteAllText( Path.Combine( directory, ConfigTokens.PathNames.OnboardingJson ),
            """{"schemaVersion":1,"tour":"Completed","tipsAcknowledged":true}""" );
    }

    public string Root { get; }

    public Dictionary<string, string> Environment { get; }

    /// <summary>Create owned aliases after explicit physical opt-in; this method does not connect or send input.</summary>
    public void BridgeCompositor( IReadOnlyDictionary<string, string> inherited )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        var runtime = inherited.GetValueOrDefault( LocalNames.XDGRUNTIMEDIR, "" );
        var signature = inherited.GetValueOrDefault( LocalNames.HYPRLANDINSTANCESIGNATURE, "" );
        var display = inherited.GetValueOrDefault( LocalNames.WAYLANDDISPLAY, "" );
        if ( !Path.IsPathFullyQualified( runtime ) ||
             string.IsNullOrEmpty( signature ) ||
             signature is ConfigTokens.StorageNames.CurrentDirectory or StorageNames.ParentDirectory ||
             Path.GetFileName( signature ) != signature ||
             string.IsNullOrEmpty( display ) )
        {
            throw new ArgumentException( "Run this from the owner's Hyprland Wayland session." );
        }

        var socket = Path.IsPathFullyQualified( display ) ? display : Path.Combine( runtime, display );
        var commands = Path.Combine( runtime, PathNames.Hypr, signature, LocalNames.SocketSock );
        RequireSocket( socket );
        RequireSocket( commands );
        var ownRuntime = Environment[EnvironmentNames.XDGRUNTIMEDIR];
        var aliases = Path.Combine( ownRuntime, PathNames.Hypr, LocalNames.Baseline );
        Directory.CreateDirectory( aliases );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( Path.GetDirectoryName( aliases )!, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            File.SetUnixFileMode( aliases, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        File.CreateSymbolicLink( Path.Combine( ownRuntime, LocalNames.Physical ), socket );
        File.CreateSymbolicLink( Path.Combine( aliases, LocalNames.SocketSock ), commands );
        Environment[EnvironmentNames.WAYLANDDISPLAY] = "physical";
        Environment[EnvironmentNames.HYPRLANDINSTANCESIGNATURE] = "baseline";
    }

    private static void RequireSocket( string path )
    {
        var info = LinuxFiles.Read( LinuxFiles.Resolve( path ) );
        if ( (info.Mode & 0xf000) != 0xc000 || info.User != LinuxFiles.CurrentUser )
        {
            throw new ArgumentException( "The selected compositor socket must belong to the current user." );
        }
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        Directory.Delete( Root, recursive: true );
        _disposed = true;
    }
}

file static class LocalNames
{
    internal const string Baseline = "baseline";

    internal const string CUTF8 = "C.UTF-8";

    internal const string HYPRLANDINSTANCESIGNATURE = "HYPRLAND_INSTANCE_SIGNATURE";

    internal const string LANG = "LANG";

    internal const string Physical = "physical";

    internal const string Sm = "sm-";

    internal const string SocketSock = ".socket.sock";

    internal const string USER = "USER";

    internal const string WAYLANDDISPLAY = "WAYLAND_DISPLAY";

    internal const string XDGCURRENTDESKTOP = "XDG_CURRENT_DESKTOP";

    internal const string XDGRUNTIMEDIR = "XDG_RUNTIME_DIR";

    internal const string XDGSESSIONTYPE = "XDG_SESSION_TYPE";
}
