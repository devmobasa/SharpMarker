using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class SessionCli
{
    private static async Task DaemonCapture( OwnedOverlay overlay, string config, string target, CancellationToken cancellation )
    {
        var daemon = await overlay
            .Launch( "daemon", [
                CliOptions.Daemon, LocalNames.FreezeOnShow, LocalNames.NoExitAfterCapture, CliOptions.SessionFile, target,
                CliOptions.Config, config
            ], mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 500, cancellation )
            .ConfigureAwait( false );

        await Control( overlay, LocalNames.ShowFirst, LocalNames.Toggle, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, daemon.Process, "First daemon activation", cancellation: cancellation )
            .ConfigureAwait( false );

        await daemon
            .SnapshotUntil( Frozen, "--freeze-on-show must freeze the first activation", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Screenshot: full screen to clipboard" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                .ClipboardTypes( )
                .ConfigureAwait( false )).Contains( ProtocolNames.ImagePng ), daemon.Process, "Screenshot on the owned clipboard", cancellation: cancellation )
            .ConfigureAwait( false );

        var clipboard = await overlay
            .ClipboardRead( FormatNames.ImagePng )
            .ConfigureAwait( false );

        Proof.Require( clipboard is { Length: > 0 } &&
                       await overlay
                           .Mapped( )
                           .ConfigureAwait( false ) &&
                       !daemon.Process.HasExited, "--no-exit-after-capture must keep a successful clipboard screenshot open" );

        var before = await File
            .ReadAllBytesAsync( target, cancellation )
            .ConfigureAwait( false );

        var refused = await Client( overlay, LocalNames.ClearRunning, [CliOptions.ClearSession, CliOptions.SessionFile, target], cancellation )
            .ConfigureAwait( false );

        var after = await File
            .ReadAllBytesAsync( target, cancellation )
            .ConfigureAwait( false );

        Proof.Require( refused.Process.ExitCode == 1 &&
                       before
                           .AsSpan( )
                           .SequenceEqual( after ), "Clear must refuse the running daemon without changing its saved root" );

        var otherState = Directory.CreateDirectory( overlay.Private( "TMPDIR", LocalNames.OtherState ) ).FullName;

        var other = await Client( overlay, LocalNames.ClearOtherProfile, [CliOptions.ClearSession, CliOptions.SessionFile, target], cancellation,
                new Dictionary<string, string> { [ConfigTokens.EnvironmentNames.XDGSTATEHOME] = otherState } )
            .ConfigureAwait( false );

        Proof.Require( other.Process.ExitCode == 1 && other.Log.Contains( "session is active in another", StringComparison.Ordinal ),
            "A different profile must refuse clearing a shared live session" );

        await Control( overlay, "hide", LocalNames.Toggle, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => !await overlay
                .Mapped( )
                .ConfigureAwait( false ), daemon.Process, "Daemon hide", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await Control( overlay, LocalNames.ShowSecond, LocalNames.Toggle, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, daemon.Process, "Second daemon activation", cancellation: cancellation )
            .ConfigureAwait( false );

        await daemon
            .SnapshotUntil( Frozen, "--freeze-on-show must freeze the next activation too", cancellation: cancellation )
            .ConfigureAwait( false );

        await Control( overlay, "stop", WidgetCommands.Stop, cancellation )
            .ConfigureAwait( false );

        Proof.Require( await daemon
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0, "The private daemon must save and stop cleanly" );
    }

    private static async Task Resume( OwnedOverlay overlay, string config, string target, CancellationToken cancellation )
    {
        var before = await File
            .ReadAllBytesAsync( target, cancellation )
            .ConfigureAwait( false );

        var enabled = JsonNode.Parse( await File
            .ReadAllTextAsync( config, cancellation )
            .ConfigureAwait( false ) )!.AsObject( );

        enabled[PropertyNames.Session]![ToolingTokens.PropertyNames.Save] = true;
        enabled[PropertyNames.Session]![PropertyNames.RestoreOnStart] = true;
        var enabledPath = overlay.Config( LocalNames.EnabledSessionJson, enabled );
        var fresh = await overlay
            .Launch( LocalNames.NoResume, [CliOptions.Active, CliOptions.NoResumeSession, CliOptions.Config, enabledPath], cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( (await fresh
                           .Snapshot( cancellation: cancellation )
                           .ConfigureAwait( false )).Shapes.Count ==
                       0, "--no-resume-session must start with an empty drawing" );

        await overlay
            .Point( "move 600 500\ndown\nmove 800 550\nup\nwarp 2 700", cancellation )
            .ConfigureAwait( false );

        await fresh
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "A fresh run must remain drawable", cancellation: cancellation )
            .ConfigureAwait( false );

        await fresh
            .Stop( )
            .ConfigureAwait( false );

        var after = await File
            .ReadAllBytesAsync( target, cancellation )
            .ConfigureAwait( false );

        Proof.Require( before
            .AsSpan( )
            .SequenceEqual( after ), "--no-resume-session must leave saved data unchanged after drawing and shutdown" );

        var resumed = await overlay
            .Launch( "resumed", [CliOptions.Active, LocalNames.ResumeSession, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( (await resumed
                           .Snapshot( cancellation: cancellation )
                           .ConfigureAwait( false )).Shapes.Count ==
                       7, "--resume-session must restore despite disabled config restore" );

        await resumed
            .Stop( )
            .ConfigureAwait( false );
    }

    private static bool Frozen( AppSnapshot snapshot ) => snapshot
                                                              .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                                              ?.GetValue<bool>( ) ==
                                                          true;

    private static async Task Control( OwnedOverlay overlay, string name, string command, CancellationToken cancellation )
    {
        var client = await Client( overlay, name, [command], cancellation )
            .ConfigureAwait( false );

        Proof.Require( client.Process.ExitCode == 0, command + " must succeed in the private profile" );
    }

    private static async Task<OverlayApp> Client( OwnedOverlay overlay, string name, string[] arguments, CancellationToken cancellation,
        IReadOnlyDictionary<string, string>? environment = null )
    {
        var client = await overlay
            .Launch( name, arguments, environment, diagnostics: false, mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        await client
            .Exit( 15 )
            .ConfigureAwait( false );

        return client;
    }
}

file static class LocalNames
{
    internal const string ClearOtherProfile = "clear-other-profile";

    internal const string ClearRunning = "clear-running";

    internal const string EnabledSessionJson = "enabled-session.json";

    internal const string FreezeOnShow = "--freeze-on-show";

    internal const string NoExitAfterCapture = "--no-exit-after-capture";

    internal const string NoResume = "no-resume";

    internal const string OtherState = "other-state";

    internal const string ResumeSession = "--resume-session";

    internal const string ShowFirst = "show-first";

    internal const string ShowSecond = "show-second";

    internal const string Toggle = "--toggle";
}
