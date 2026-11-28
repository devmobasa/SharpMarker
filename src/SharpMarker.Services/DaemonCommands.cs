using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Services;

/// <summary>A public command name accepted by the daemon CLI, with its resolved request and listing label.</summary>
public sealed record DaemonCommand( string Name, string Label, DaemonControl Control, string? CommandName, bool WayscriberAlias = false );

/// <summary>The CLI and listener share the catalogue boundary; internal and non-bindable commands cannot cross it.</summary>
public static class DaemonCommands
{
    public const string CaptureRegionAlias = "capture_region";

    public static ImmutableArray<DaemonCommand> All { get; } = Create( );

    private static readonly FrozenDictionary<string, DaemonCommand> Names = All.ToFrozenDictionary( command => command.Name, StringComparer.Ordinal );

    public static bool IsCommand( string? name ) => name is not null && (name == CaptureRegionAlias || IsDaemonCommand( name ));

    public static DaemonCommand? Resolve( string name ) => Names.GetValueOrDefault( name );

    /// <summary>The region alias follows the daemon's current capture preference, including live reload.</summary>
    public static string ResolveInDaemon( string name, AppConfig config )
    {
        if ( name == CaptureRegionAlias )
        {
            return config.Capture.CopyToClipboard ? CommandNames.CaptureClipboardRegion : CommandNames.CaptureFileRegion;
        }

        return name;
    }

    private static bool IsDaemonCommand( string name ) => CommandSpecifications.ByName.TryGetValue( name, out var command ) && CrossesTheBoundary( command );

    /// <summary>A command the daemon runs by name: bindable, shown somewhere, and needing no value from a panel or editor.</summary>
    private static bool CrossesTheBoundary( CommandSpecification command ) =>
        command is { Bindable: true, Exposure: not CommandVisibility.None, RequiresValue: false };

    private static ImmutableArray<DaemonCommand> Create( )
    {
        IEnumerable<DaemonCommand> aliases =
        [
            Alias( LocalNames.CaptureFull, CommandNames.CaptureFullScreen ),
            Alias( LocalNames.CaptureWindow, CommandNames.CaptureActiveWindow ),
            new( CaptureRegionAlias, "Screenshot: region", DaemonControl.ExecuteCommand, CaptureRegionAlias, true ),
            Alias( LocalNames.ToggleBoardPicker, CommandNames.ToggleSceneList ),
            new( LocalNames.ToggleLightMode, "Toggle passthrough", DaemonControl.TogglePassthrough, null, true ),
            new( LocalNames.LightDrawToggle, "Toggle drawing in passthrough", DaemonControl.DrawToggle, null, true ),
            new( LocalNames.LightDrawOn, "Start held drawing in passthrough", DaemonControl.DrawOn, null, true ),
            new( LocalNames.LightDrawOff, "End held drawing in passthrough", DaemonControl.DrawOff, null, true )
        ];

        return CommandSpecifications.All
            .Where( CrossesTheBoundary )
            .Select( command => new DaemonCommand( command.Name, command.Label, DaemonControl.ExecuteCommand, command.Name ) )
            .Concat( aliases )
            .OrderBy( command => command.Name, StringComparer.Ordinal )
            .ToImmutableArray( );
    }

    /// <summary>A Wayscriber name for a command the daemon runs; an alias for any other command fails when the table is built.</summary>
    private static DaemonCommand Alias( string name, string command )
    {
        if ( !IsDaemonCommand( command ) )
        {
            throw new KeyNotFoundException( command );
        }

        return new( name, CommandSpecifications.ByName[command].Label, DaemonControl.ExecuteCommand, command, true );
    }
}

file static class LocalNames
{
    internal const string CaptureFull = "capture_full";

    internal const string CaptureWindow = "capture_window";

    internal const string ToggleBoardPicker = "toggle_board_picker";

    internal const string ToggleLightMode = "toggle_light_mode";

    internal const string LightDrawToggle = "light_draw_toggle";

    internal const string LightDrawOn = "light_draw_on";

    internal const string LightDrawOff = "light_draw_off";
}
