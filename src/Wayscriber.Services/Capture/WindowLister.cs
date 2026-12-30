using System.Text.Json;
using Wayscriber.Domain;
using Wayscriber.Services.Processes;

namespace Wayscriber.Services.Capture;

/// <summary>A window as the output shows it, relative to the output and cut to it, and its whole size in logical pixels.</summary>
public readonly record struct ListedWindow( Rect2 Visible, Size2 Size );

/// <summary>
/// The windows a region picker can snap to on one output, from the compositor's own IPC: Hyprland's hyprctl or Sway's swaymsg. A window counts
/// when that output shows it: mapped, not hidden, and on the output's visible or special workspace, or pinned. Each is given relative to
/// the output and clipped to it, topmost first. Other compositors offer none, and the picker selects regions only.
/// </summary>
public sealed class WindowLister( IProcessRunner? runner = null, string hyprctl = "hyprctl", string swaymsg = "swaymsg", TimeProvider? time = null )
{
    private readonly IProcessRunner _runner = runner ?? new ProcessRunner( );

    public async Task<IReadOnlyList<ListedWindow>> ListAsync( CaptureGeometry output, CancellationToken stop )
    {
        if ( string.IsNullOrEmpty( output.Name ) )
        {
            return [];
        }

        if ( !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.HYPRLANDINSTANCESIGNATURE ) ) )
        {
            var monitors = await AskHyprlandAsync( "monitors", stop )
                .ConfigureAwait( false );

            var clients = monitors is null
                ? null
                : await AskHyprlandAsync( "clients", stop )
                    .ConfigureAwait( false );

            return monitors is null || clients is null ? [] : HyprlandListing( monitors, clients, output );
        }

        if ( !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.SWAYSOCK ) ) )
        {
            var tree = await RunAsync( swaymsg, [CliOptions.T, ProtocolNames.GetTree, CliOptions.R], stop )
                .ConfigureAwait( false );

            return tree is null ? [] : SwayListing( tree, output );
        }

        return [];
    }

    private Task<string?> AskHyprlandAsync( string request, CancellationToken stop )
    {
        if ( runner is not null || time is null || hyprctl != "hyprctl" )
        {
            return RunAsync( hyprctl, [CliOptions.J, request], stop );
        }

        return HyprlandRequests.AskJsonAsync( request, time, token => RunAsync( hyprctl, [CliOptions.J, request], token ), stop );
    }

    private async Task<string?> RunAsync( string executable, string[] arguments, CancellationToken stop )
    {
        var result = await _runner
            .RunAsync( executable, arguments, new( TimeSpan.FromSeconds( 2 ), 4 * 1024 * 1024, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        return result.Success ? result.Text : null;
    }

    /// <summary>How Hyprland stacks what an output shows, topmost first.</summary>
    private enum Layer
    {
        Special, Pinned, Fullscreen, Floating, Tiled
    }

    /// <summary>
    /// Hyprland's windows shown on <paramref name="output"/>, topmost first: a shown special workspace's windows, then pinned ones, then the
    /// active workspace's fullscreen window, which hides the rest of that workspace; otherwise floating windows above tiled ones, the most
    /// recently focused first. A floating window placed on a neighbouring output counts for the part it puts on this output, when its own
    /// workspace is shown; tiled windows stay on their own output.
    /// </summary>
    internal static IReadOnlyList<Rect2> HyprlandWindows( string monitorsJson, string clientsJson, CaptureGeometry output ) =>
    [
        .. HyprlandListing( monitorsJson, clientsJson, output )
            .Select( window => window.Visible )
    ];

    /// <summary>As <see cref="HyprlandWindows"/>, with each window's whole size.</summary>
    internal static IReadOnlyList<ListedWindow> HyprlandListing( string monitorsJson, string clientsJson, CaptureGeometry output )
    {
        try
        {
            using var monitors = JsonDocument.Parse( monitorsJson );
            using var clients = JsonDocument.Parse( clientsJson );
            if ( monitors.RootElement.ValueKind != JsonValueKind.Array || clients.RootElement.ValueKind != JsonValueKind.Array )
            {
                return [];
            }

            var all = monitors
                .RootElement.EnumerateArray( )
                .ToArray( );

            var monitor = all.FirstOrDefault( candidate => Text( candidate, "name" ) == output.Name );
            if ( monitor.ValueKind != JsonValueKind.Object || Number( monitor, "id" ) is not { } id )
            {
                return [];
            }

            var shown = Workspaces( monitor );
            var shownAnywhere = all
                .Select( Workspaces )
                .SelectMany( other => new[] { other.Active, other.Special } )
                .OfType<int>( )
                .ToHashSet( );

            var windows = clients
                .RootElement.EnumerateArray( )
                .Select( client => HyprlandCandidate( client, id, shown, shownAnywhere, output ) )
                .OfType<(ListedWindow Window, Layer Layer, int Focus)>( )
                .ToList( );

            // A fullscreen window hides the rest of its workspace; pinned windows and a shown special workspace stay above it.
            if ( windows.Any( window => window.Layer == Layer.Fullscreen ) )
            {
                windows.RemoveAll( window => window.Layer > Layer.Fullscreen );
            }

            return
            [
                .. windows
                    .OrderBy( window => window.Layer )
                    .ThenBy( window => window.Focus )
                    .Select( window => window.Window )
            ];
        }
        catch ( JsonException )
        {
            return [];
        }
    }

    /// <summary>A monitor's active workspace and its shown special workspace, if any.</summary>
    private static (int? Active, int? Special) Workspaces( JsonElement monitor ) => (
        monitor.TryGetProperty( LocalNames.ActiveWorkspace, out var active ) ? Number( active, "id" ) : null,
        monitor.TryGetProperty( LocalNames.SpecialWorkspace, out var special ) && Number( special, "id" ) is { } id && id != 0 ? id : null);

    /// <summary>One Hyprland client as the picker's output shows it, or null when that output does not show it.</summary>
    private static (ListedWindow Window, Layer Layer, int Focus)? HyprlandCandidate( JsonElement client, int monitor, (int? Active, int? Special) shown,
        HashSet<int> shownAnywhere, CaptureGeometry output )
    {
        var workspace = client.TryGetProperty( LocalNames.Workspace, out var place ) ? Number( place, "id" ) : null;
        var (pinned, floating, here) = (Flag( client, "pinned" ), Flag( client, "floating" ), Number( client, "monitor" ) == monitor);
        var special = here && shown.Special is not null && workspace == shown.Special;
        var counts = here ? special || workspace == shown.Active || pinned : (floating || pinned) && workspace is { } other && shownAnywhere.Contains( other );
        if ( !counts || !Visible( client ) || WindowGeometry.Hyprland( client ) is not { } bounds || Clip( bounds, output ) is not { } clipped )
        {
            return null;
        }

        var layer = special ? Layer.Special : pinned ? Layer.Pinned : here && Fullscreen( client ) ? Layer.Fullscreen : floating ? Layer.Floating : Layer.Tiled;

        return (new( clipped, new( bounds.Width, bounds.Height ) ), layer, Number( client, "focusHistoryID" ) ?? int.MaxValue);
    }

    /// <summary>Mapped, not hidden, and not reported invisible.</summary>
    private static bool Visible( JsonElement client ) => Flag( client, "mapped" ) &&
                                                         !Flag( client, "hidden" ) &&
                                                         !(client.TryGetProperty( LocalNames.Visible, out var visible ) &&
                                                           visible.ValueKind == JsonValueKind.False);

    /// <summary>Hyprland reports fullscreen as a mode number, or as a flag in older versions.</summary>
    private static bool Fullscreen( JsonElement client ) => client.TryGetProperty( LocalNames.Fullscreen, out var mode ) &&
                                                            (mode.ValueKind == JsonValueKind.True ||
                                                             mode.ValueKind == JsonValueKind.Number && mode.TryGetInt32( out var value ) && value > 0);

    /// <summary>Sway's windows on the workspace <paramref name="output"/> shows: floating ones above tiled ones, later floating above earlier.</summary>
    internal static IReadOnlyList<Rect2> SwayWindows( string treeJson, CaptureGeometry output ) =>
    [
        .. SwayListing( treeJson, output )
            .Select( window => window.Visible )
    ];

    /// <summary>As <see cref="SwayWindows"/>, with each window's whole size.</summary>
    internal static IReadOnlyList<ListedWindow> SwayListing( string treeJson, CaptureGeometry output )
    {
        try
        {
            using var tree = JsonDocument.Parse( treeJson );
            var node = Children( tree.RootElement, "nodes" )
                .FirstOrDefault( candidate => Text( candidate, "type" ) == LocalNames.Output && Text( candidate, "name" ) == output.Name );

            var current = node.ValueKind == JsonValueKind.Object ? Text( node, LocalNames.CurrentWorkspace ) : null;
            var workspace = node.ValueKind == JsonValueKind.Object
                ? Children( node, "nodes" )
                    .FirstOrDefault( candidate => Text( candidate, "type" ) == LocalNames.Workspace && Text( candidate, "name" ) == current )
                : default;

            if ( workspace.ValueKind != JsonValueKind.Object )
            {
                return [];
            }

            var floating = Children( workspace, ProtocolNames.FloatingNodes )
                .SelectMany( Views )
                .Reverse( );

            var tiled = Children( workspace, "nodes" )
                .SelectMany( Views );

            return
            [
                .. floating
                    .Concat( tiled )
                    .Select( view =>
                        WindowGeometry.Sway( view ) is { } bounds && Clip( bounds, output ) is { } clipped
                            ? new ListedWindow( clipped, new( bounds.Width, bounds.Height ) )
                            : ( ListedWindow? ) null )
                    .OfType<ListedWindow>( )
            ];
        }
        catch ( JsonException )
        {
            return [];
        }
    }

    /// <summary>The visible windows in a Sway container, depth first: containers with no children of their own.</summary>
    private static IEnumerable<JsonElement> Views( JsonElement node )
    {
        var children = Children( node, "nodes" )
            .Concat( Children( node, ProtocolNames.FloatingNodes ) )
            .ToArray( );

        if ( children.Length > 0 )
        {
            return children.SelectMany( Views );
        }

        return !node.TryGetProperty( LocalNames.Visible, out var visible ) || visible.ValueKind == JsonValueKind.True ? [node] : [];
    }

    private static IEnumerable<JsonElement> Children( JsonElement node, string name ) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty( name, out var children ) && children.ValueKind == JsonValueKind.Array
            ? children.EnumerateArray( )
            : [];

    /// <summary>A window relative to the output, cut to it; null when nothing of it is on the output.</summary>
    private static Rect2? Clip( Rect2 bounds, CaptureGeometry output )
    {
        var relative = new Rect2( bounds.Left - output.X, bounds.Top - output.Y, bounds.Right - output.X, bounds.Bottom - output.Y );

        return relative.Intersect( new( 0, 0, output.LogicalWidth, output.LogicalHeight ) ) is { Width: > 0, Height: > 0 } clipped ? clipped : null;
    }

    private static int? Number( JsonElement node, string name ) =>
        node.ValueKind == JsonValueKind.Object &&
        node.TryGetProperty( name, out var value ) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32( out var number )
            ? number
            : null;

    private static string? Text( JsonElement node, string name ) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty( name, out var value ) && value.ValueKind == JsonValueKind.String
            ? value.GetString( )
            : null;

    private static bool Flag( JsonElement node, string name ) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty( name, out var value ) && value.ValueKind == JsonValueKind.True;
}

file static class LocalNames
{
    internal const string ActiveWorkspace = "activeWorkspace";

    internal const string CurrentWorkspace = "current_workspace";

    internal const string Fullscreen = "fullscreen";

    internal const string Output = "output";

    internal const string SpecialWorkspace = "specialWorkspace";

    internal const string Visible = "visible";

    internal const string Workspace = "workspace";
}
