using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Proofs.Demos;

/// <summary>Third-output hotplug with Include new monitors both off and on, inside separate owned compositors.</summary>
internal static class MonitorNewOutputs
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.ProofName,
        "An unknown third monitor is left out, or joins only while connected without saving a role.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int ThirdLeft = Width * 2;

    private const int LayoutWidth = Width * 3;

    private const int SettlingMilliseconds = 1200;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        Proof.Require( options.Compositor == LocalNames.Hyprland, "This proof needs the owned Hyprland's native layer listing." );

        return new( )
        {
            [LocalNames.Excluded] = await Hotplug( options, false, cancellation ).ConfigureAwait( false ),
            [LocalNames.Included] = await Hotplug( options, true, cancellation ).ConfigureAwait( false )
        };
    }

    private static async Task<JsonObject> Hotplug( ProofOptions options, bool include, CancellationToken cancellation )
    {
        var showing = include ? LocalNames.Included : LocalNames.Excluded;
        await using var overlay = await OwnedOverlay.Start( options, showing, Width, Height, cancellation: cancellation ).ConfigureAwait( false );
        await overlay.AddOutput( overlay.SecondOutput, Width, Height, Width, cancellation: cancellation ).ConfigureAwait( false );

        var settings = new ConfigTokens.AppConfig
        {
            Overlay = new( )
            {
                DefaultMode = ConfigTokens.OverlayMode.Whiteboard,
                UseSeveralMonitors = true,
                PagePerMonitor = true,
                Monitors = new( )
                {
                    IncludeNew = include,
                    Roles = [new( ) { Name = overlay.TestOutput, Output = overlay.TestOutput },
                        new( ) { Name = overlay.SecondOutput, Output = overlay.SecondOutput }]
                }
            },
            Session = new( ) { Save = false },
            Toolbar = new( ) { IdleFade = false }
        };
        var authored = ConfigTokens.ConfigurationStore.Format( settings );
        var config = overlay.Config( LocalNames.Config, JsonNode.Parse( authored )!.AsObject( ) );
        var app = await overlay.Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );
        await app.SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 2, "Both known monitors show", cancellation: cancellation )
            .ConfigureAwait( false );
        var original = File.ReadAllText( config );

        await ConnectThird( overlay, app, include, cancellation ).ConfigureAwait( false );
        if ( include )
        {
            await DrawOnThird( overlay, app, cancellation ).ConfigureAwait( false );
        }

        await overlay.RemoveOutput( LocalNames.Third, cancellation ).ConfigureAwait( false );
        await app.SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 2, "The third output leaves", cancellation: cancellation )
            .ConfigureAwait( false );
        await ConnectThird( overlay, app, include, cancellation ).ConfigureAwait( false );
        var final = await app.Snapshot( "reconnected.png", cancellation ).ConfigureAwait( false );
        Proof.Require( File.ReadAllText( config ) == original, "Hotplug must not write roles or runtime choices to authored configuration." );
        Proof.Require( !final.Session.ToJsonString( ).Contains( LocalNames.Third, StringComparison.Ordinal ),
            "The temporary output must not acquire a persistent page binding." );

        return new JsonObject
        {
            [LocalNames.IncludeNew] = include,
            [LocalNames.Monitors] = MonitorSteps.Monitored( final ),
            [LocalNames.Unchanged] = true,
            [LocalNames.Reconnected] = true
        };
    }

    private static async Task ConnectThird( OwnedOverlay overlay, OverlayApp app, bool include, CancellationToken cancellation )
    {
        await overlay.AddOutput( LocalNames.Third, Width, Height, ThirdLeft, cancellation: cancellation ).ConfigureAwait( false );
        await Task.Delay( SettlingMilliseconds, cancellation ).ConfigureAwait( false );
        await app.SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == (include ? 3 : 2),
            "The new output follows Include new monitors", cancellation: cancellation ).ConfigureAwait( false );
        var mapped = await MonitorSteps.MappedOn( overlay, [LocalNames.Third] ).ConfigureAwait( false );
        Proof.Require( mapped == include, "The third output's actual layer mapping must follow Include new monitors." );
    }

    private static async Task DrawOnThird( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay.Gesture( "move 1700 300\nsleep 150\ndown\nsleep 60\npath 1800,300 1900,300 2000,300 2100,300 2200,300\nsleep 150\nup",
            LayoutWidth, Height, cancellation, desktop: true ).ConfigureAwait( false );
        await app.SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "One shared-page stroke reaches the temporary output",
            cancellation: cancellation ).ConfigureAwait( false );
        var inked = await MonitorSteps.InkedAt( overlay, LocalNames.Third, "third-stroke.png", (180, 300), 1, cancellation )
            .ConfigureAwait( false );
        Proof.Require( inked, "The third output must paint the primary canvas's stroke at its desktop position." );
    }
}

file static class LocalNames
{
    internal const string ProofName = "monitor-new";

    internal const string Config = "monitor-new.json";

    internal const string Hyprland = "hyprland";

    internal const string Third = "THIRD";

    internal const string Excluded = "include-off";

    internal const string Included = "include-on";

    internal const string IncludeNew = "includeNew";

    internal const string Monitors = "monitors";

    internal const string Unchanged = "authoredConfigurationUnchanged";

    internal const string Reconnected = "reconnected";
}
