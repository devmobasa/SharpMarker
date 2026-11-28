using System.Text.Json.Nodes;
using SharpMarker.Proofs.Spikes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The command-line form that <c>--print-binds hyprland-lua --cli</c> prints, proven in the owned compositor: Scroll_Lock runs
/// <c>--draw-on</c> on press and <c>--draw-off</c> on release through two bindings on the same key, held with an acknowledged virtual
/// keyboard. Holding the key draws while the terminal keeps its focus; releasing it passes input through, including after Shift was
/// pressed and released during the hold.
/// </summary>
internal static class PassthroughHoldCli
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.PassthroughHoldCli, "Hold Scroll_Lock to draw through the command-line bindings.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var launcher = overlay.Private( "TMPDIR", "wayscriber" );
        await File
            .WriteAllTextAsync( launcher, "#!/bin/sh\nexec " +
                                          string.Join( ' ', options
                                              .Command( )
                                              .Select( Quote ) ) +
                                          " \"$@\"\n", cancellation )
            .ConfigureAwait( false );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( launcher, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        var binds = $$"""
                      hl.bind("Scroll_Lock", hl.dsp.exec_cmd("{{launcher}} --draw-on"), {locked=true, ignore_mods=true})
                      hl.bind("Scroll_Lock", hl.dsp.exec_cmd("{{launcher}} --draw-off"), {locked=true, release=true, ignore_mods=true, transparent=true})

                      """;

        await File
            .AppendAllTextAsync( Path.Combine( overlay.Nested.Root, ToolingTokens.PathNames.HyprLua ), binds, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Nested.Control( ["reload"], cancellation )
            .ConfigureAwait( false );

        var terminal = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], "terminal", confined: true );
        await OwnedOverlay
            .WaitAsync( async ( ) => await Active( overlay )
                .ConfigureAwait( false ) is not null, terminal, "The terminal", cancellation: cancellation )
            .ConfigureAwait( false );

        var target = await Active( overlay )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PassthroughHoldCliJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "daemon", [CliOptions.Daemon, CliOptions.Active, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F6 )
            .ConfigureAwait( false );

        await Until( Passing, "F6 passing input through" )
            .ConfigureAwait( false );

        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held && !Passing( snapshot ), "--draw-on taking input to draw" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 400 300\ndown\nmove 560 380\nup", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "A drag drawing while the key is held" )
            .ConfigureAwait( false );

        Proof.Require( await Active( overlay )
                           .ConfigureAwait( false ) ==
                       target, "Drawing must leave the terminal its focus" );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "--draw-off passing input through" )
            .ConfigureAwait( false );

        // Shift pressed and released during the hold must not keep the release from arriving.
        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held, "The key held again" )
            .ConfigureAwait( false );

        await keyboard
            .Send( LocalNames.DownShift )
            .ConfigureAwait( false );

        await keyboard
            .Send( LocalNames.UpShift )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "The release after Shift during the hold" )
            .ConfigureAwait( false );

        await keyboard
            .Finish( )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.CliPressTakesInputAndDraws] = true,
            [ProtocolNames.DrawingKeepsTheTerminalFocus] = true,
            [LocalNames.CliReleasePassesInputThrough] = true,
            [LocalNames.ReleaseArrivesAfterShiftDuringTheHold] = true
        };
    }

    private static string Quote( string argument ) => "'" + argument.Replace( "'", "'\\''", StringComparison.Ordinal ) + "'";

    private static string? Drawing( AppSnapshot snapshot ) => snapshot
        .State[PropertyNames.PropertyNamesDrawing]
        ?.GetValue<string>( );

    private static bool Passing( AppSnapshot snapshot ) => snapshot
                                                               .State[PropertyNames.PassingThrough]
                                                               ?.GetValue<bool>( ) ==
                                                           true;

    private static async Task<string?> Active( OwnedOverlay overlay ) =>
        (await overlay
            .Query( "activewindow" )
            .ConfigureAwait( false ))?[PropertyNames.Address]
        ?.GetValue<string>( );
}

file static class LocalNames
{
    internal const string CliPressTakesInputAndDraws = "cli_press_takes_input_and_draws";

    internal const string CliReleasePassesInputThrough = "cli_release_passes_input_through";

    internal const string DownShift = "down Shift";

    internal const string PassthroughHoldCli = "passthrough-hold-cli";

    internal const string PassthroughHoldCliJson = "passthrough-hold-cli.json";

    internal const string ReleaseArrivesAfterShiftDuringTheHold = "release_arrives_after_shift_during_the_hold";

    internal const string UpShift = "up Shift";
}
