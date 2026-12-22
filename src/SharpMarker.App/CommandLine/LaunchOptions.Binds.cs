namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    /// <summary><c>--print-binds</c>: the compositor syntax to print passthrough's bindings in, <c>hyprland-lua</c> or <c>hyprland-conf</c>.</summary>
    internal string? PrintBinds { get; init; }

    /// <summary><c>--cli</c>: print the command-line bindings instead of the portal ones.</summary>
    internal bool CliBinds { get; init; }

    /// <summary><c>--portal</c>: print the portal bindings, which are the default form.</summary>
    internal bool PortalBinds { get; init; }

    private static string ParseBinds( string value ) => value is ProtocolNames.HyprlandLua or ProtocolNames.HyprlandConf
        ? value
        : throw new ArgumentException( "--print-binds requires hyprland-lua or hyprland-conf." );

    private void ValidateBindOptions( bool overlayOptions )
    {
        if ( (CliBinds || PortalBinds) && PrintBinds is null )
        {
            throw new ArgumentException( "--cli and --portal require --print-binds." );
        }

        if ( PrintBinds is not null &&
             (overlayOptions ||
              Control is not null ||
              PrintConfig ||
              About ||
              CheckUpdate ||
              Config is not null ||
              SessionAction is not null ||
              Setup is not null) )
        {
            throw new ArgumentException( "--print-binds cannot be combined with other actions or options." );
        }
    }
}
