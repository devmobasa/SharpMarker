using System.Text.Json;
using SharpMarker.Services.Processes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Diagnostics;

/// <summary>The desktop the environment names, and the version of a compositor Wayscriber knows how to ask.</summary>
internal static class DesktopProbe
{
    private const int VersionOutputBytes = 64 * 1024;

    internal static async Task<DoctorDesktop> ReadAsync( Func<string, string?> environment, IProcessRunner runner, TimeSpan deadline, CancellationToken stop )
    {
        var compositor = await CompositorAsync( environment, runner, deadline, stop )
            .ConfigureAwait( false );

        return new( Value( environment, EnvironmentNames.XDGCURRENTDESKTOP ), Value( environment, EnvironmentNames.XDGSESSIONTYPE ),
            Value( environment, ConfigTokens.EnvironmentNames.WAYLANDDISPLAY ), compositor );
    }

    private static string? Value( Func<string, string?> environment, string name ) => environment( name ) is { Length: > 0 } value ? value : null;

    /// <summary>Hyprland and Sway each set their own socket variable; another compositor reports only what the environment says.</summary>
    private static async Task<DoctorCompositor?> CompositorAsync( Func<string, string?> environment, IProcessRunner runner, TimeSpan deadline,
        CancellationToken stop )
    {
        if ( Value( environment, EnvironmentNames.HYPRLANDINSTANCESIGNATURE ) is not null )
        {
            var hyprland = await JsonAsync( runner, DoctorNames.Hyprctl, ["version", "-j"], deadline, stop )
                .ConfigureAwait( false );

            return new( DoctorCompositorKind.Hyprland, HyprlandVersion( hyprland ) );
        }

        if ( Value( environment, EnvironmentNames.SWAYSOCK ) is not null )
        {
            var sway = await JsonAsync( runner, DoctorNames.Swaymsg, ["-t", "get_version"], deadline, stop )
                .ConfigureAwait( false );

            return new( DoctorCompositorKind.Sway, Text( sway, DoctorNames.SwayVersion ) );
        }

        return null;
    }

    /// <summary><c>hyprctl version -j</c> names the release in <c>version</c>; older releases name only the <c>tag</c>.</summary>
    internal static string? HyprlandVersion( string? json ) => Text( json, DoctorNames.HyprlandVersion ) ?? Text( json, DoctorNames.HyprlandTag );

    private static async Task<string?> JsonAsync( IProcessRunner runner, string program, IReadOnlyList<string> arguments, TimeSpan deadline,
        CancellationToken stop )
    {
        var result = await runner
            .RunAsync( program, arguments, new( deadline, VersionOutputBytes, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        return result.Success ? result.Text : null;
    }

    internal static string? Text( string? json, string property )
    {
        if ( json is null )
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse( json );

            return document.RootElement.TryGetProperty( property, out var value ) && value.ValueKind == JsonValueKind.String ? value.GetString( ) : null;
        }
        catch ( JsonException )
        {
            return null;
        }
    }
}
