using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Passthrough over two terminals in the owned compositor. While the overlay takes input, a click on the inactive terminal draws and leaves
/// the focus where it was. With F6, the same click reaches the terminal and the compositor focuses it, while the drawing stays and nothing
/// new is drawn. The chip's Draw takes input back without leaving passthrough, so a drag draws while the focused window keeps the focus;
/// Pass through gives input back and × ends passthrough. <c>wayscriber --passthrough</c> then turns passthrough on and off from outside.
/// </summary>
internal static class Passthrough
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "passthrough", "Pass clicks to the windows below with F6 and come back with Draw.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var first = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], ProtocolNames.TerminalA, confined: true );
        await OwnedOverlay
            .WaitAsync( async ( ) => await Clients( overlay )
                                         .ConfigureAwait( false ) ==
                                     1, first, "The first terminal", cancellation: cancellation )
            .ConfigureAwait( false );

        var second = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], ProtocolNames.TerminalB, confined: true );
        await OwnedOverlay
            .WaitAsync( async ( ) => await Clients( overlay )
                                         .ConfigureAwait( false ) ==
                                     2, second, "The second terminal", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var active = await Active( overlay )
            .ConfigureAwait( false );

        var other = ((await overlay
                         .Query( "clients" )
                         .ConfigureAwait( false ))?.AsArray( ) ??
                     [])
            .OfType<JsonObject>( )
            .Single( client => client[PropertyNames.Address]
                                   ?.GetValue<string>( ) !=
                               active );

        var (x, y) = (other[PropertyNames.At]![0]!.GetValue<int>( ) + other[PropertyNames.Size]![0]!.GetValue<int>( ) / 2,
            other[PropertyNames.At]![1]!.GetValue<int>( ) + other[PropertyNames.Size]![1]!.GetValue<int>( ) / 2);

        var target = other[PropertyNames.Address]!.GetValue<string>( );

        var config = overlay.Config( LocalNames.PassthroughJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "daemon", [CliOptions.Daemon, CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        await overlay
            .Point( $"warp {x} {y}\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "A click on the overlay drawing" )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        Proof.Require( await Active( overlay )
                           .ConfigureAwait( false ) ==
                       active, "A click the overlay takes must not focus the window below" );

        await overlay
            .Press( PropertyNames.F6 )
            .ConfigureAwait( false );

        var passing = await Until( snapshot => Mode( snapshot ) == LocalNames.TokenNamesPassthrough &&
                                               snapshot
                                                   .Nodes( PropertyNames.PassthroughChip )
                                                   .Any( ), "F6 turning passthrough on with its chip" )
            .ConfigureAwait( false );

        await overlay
            .Point( $"warp {x} {y + 40}\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => await Active( overlay )
                                         .ConfigureAwait( false ) ==
                                     target, app.Process, "The click in passthrough focusing the window below", cancellation: cancellation )
            .ConfigureAwait( false );

        // Keys reach the focused terminal too: a command typed there writes a file the harness can see.
        var typed = overlay.Private( "TMPDIR", LocalNames.TypedThroughPassthrough );
        await overlay
            .Type( "printf ok > " + typed )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( typed ), app.Process, "Keys in passthrough reaching the terminal", cancellation: cancellation )
            .ConfigureAwait( false );

        using ( var shown = Png.Load( await overlay
                   .Screenshot( ProtocolNames.PassthroughPng )
                   .ConfigureAwait( false ) ) )
        {
            var dot = shown.GetPixel( x, y );
            Proof.Require( dot is { Red: > 150, Green: < 120 }, "The drawing must stay on screen in passthrough, found " + dot + " at its dot" );
        }

        var kept = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( kept.Shapes.Count == 1 && Mode( kept ) == LocalNames.TokenNamesPassthrough,
            "Passthrough must keep the drawing, draw nothing and take no keys, found " + kept.Shapes.Count + " shapes" );

        // Draw takes input back without leaving passthrough: a drag draws, and the window that has the focus keeps it.
        await Click( overlay, passing, LocalNames.PassthroughChipDraw, cancellation )
            .ConfigureAwait( false );

        var drawing = await Until( snapshot => Mode( snapshot ) == LocalNames.TokenNamesPassthrough &&
                                               Drawing( snapshot ) == TokenNames.Sticky &&
                                               snapshot
                                                   .State[PropertyNames.PassingThrough]
                                                   ?.GetValue<bool>( ) ==
                                               false, "Draw taking input back in passthrough" )
            .ConfigureAwait( false );

        await overlay
            .Point( $"warp 200 200\ndown\nmove 320 280\nup", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 2, "A drag drawing in passthrough after Draw" )
            .ConfigureAwait( false );

        Proof.Require( await Active( overlay )
                           .ConfigureAwait( false ) ==
                       target, "Drawing must leave the focused window alone" );

        await overlay
            .Screenshot( LocalNames.DrawingAgainPng )
            .ConfigureAwait( false );

        // Pass through gives input back to the desktop; × ends passthrough.
        await Click( overlay, drawing, LocalNames.PassthroughChipDraw, cancellation )
            .ConfigureAwait( false );

        var passingAgain = await Until( snapshot => Drawing( snapshot ) == TokenNames.Off &&
                                                    snapshot
                                                        .State[PropertyNames.PassingThrough]
                                                        ?.GetValue<bool>( ) ==
                                                    true, "Pass through giving input back" )
            .ConfigureAwait( false );

        await Click( overlay, passingAgain, LocalNames.PassthroughChipClose, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == TokenNames.None &&
                                 !snapshot
                                     .Nodes( PropertyNames.PassthroughChip )
                                     .Any( ), "× ending passthrough" )
            .ConfigureAwait( false );

        await Control( overlay, LocalNames.Passthrough, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == LocalNames.TokenNamesPassthrough, "--passthrough turning passthrough on" )
            .ConfigureAwait( false );

        await Control( overlay, LocalNames.Passthrough, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == TokenNames.None, "--passthrough turning passthrough off" )
            .ConfigureAwait( false );

        // Hidden, the daemon shows in passthrough at once.
        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await Control( overlay, CliOptions.Toggle, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => !await overlay
                .Mapped( )
                .ConfigureAwait( false ), app.Process, "--toggle hiding the daemon", cancellation: cancellation )
            .ConfigureAwait( false );

        await Control( overlay, LocalNames.Passthrough, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, app.Process, "--passthrough showing the hidden daemon", cancellation: cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == LocalNames.TokenNamesPassthrough, "The daemon shown by --passthrough starting in passthrough" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.ShownInPassthroughPng )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.ClickWithoutPassthroughDrawsAndKeepsFocus] = true,
            [LocalNames.PassthroughClickFocusesTheWindowBelow] = true,
            [LocalNames.PassthroughKeepsTheDrawing] = true,
            [LocalNames.DrawTakesInputBackInPassthrough] = true,
            [LocalNames.DrawingKeepsTheFocusedWindow] = true,
            [LocalNames.PassThroughGivesInputBack] = true,
            [LocalNames.CloseEndsPassthrough] = true,
            [LocalNames.KeysReachTheTerminal] = true,
            [LocalNames.DrawingStaysOnScreen] = true,
            [LocalNames.ControlTogglesPassthrough] = true,
            [LocalNames.ControlShowsAHiddenDaemonInPassthrough] = true
        };
    }

    /// <summary>Control clients run so far, so that each has its own trace.</summary>
    private static int _controls;

    private static async Task Control( OwnedOverlay overlay, string request, CancellationToken cancellation )
    {
        var name = LocalNames.Control + Interlocked.Increment( ref _controls ) + request;
        var client = await overlay
            .Launch( name, [request], diagnostics: false, mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        var code = await client
            .Exit( 8 )
            .ConfigureAwait( false );

        Proof.Require( code == 0, request + " must exit 0, not " + code );
    }

    private static string? Mode( AppSnapshot snapshot ) => snapshot
        .State[PropertyNames.ChromeMode]
        ?.GetValue<string>( );

    private static string? Drawing( AppSnapshot snapshot ) => snapshot
        .State[PropertyNames.PropertyNamesDrawing]
        ?.GetValue<string>( );

    private static async Task Click( OwnedOverlay overlay, AppSnapshot snapshot, string node, CancellationToken cancellation )
    {
        var (x, y) = OwnedOverlay.Center( snapshot
            .Nodes( node )
            .Single( ) );

        await overlay
            .Point( $"warp {x} {y}\ndown\nup", cancellation )
            .ConfigureAwait( false );
    }

    private static async Task<int> Clients( OwnedOverlay overlay ) => ((await overlay
                                                                           .Query( "clients" )
                                                                           .ConfigureAwait( false ))?.AsArray( ) ??
                                                                       []).Count;

    private static async Task<string?> Active( OwnedOverlay overlay ) =>
        (await overlay
            .Query( "activewindow" )
            .ConfigureAwait( false ))?[PropertyNames.Address]
        ?.GetValue<string>( );
}

file static class LocalNames
{
    internal const string ClickWithoutPassthroughDrawsAndKeepsFocus = "click_without_passthrough_draws_and_keeps_focus";

    internal const string CloseEndsPassthrough = "close_ends_passthrough";

    internal const string Control = "control-";

    internal const string ControlShowsAHiddenDaemonInPassthrough = "control_shows_a_hidden_daemon_in_passthrough";

    internal const string ControlTogglesPassthrough = "control_toggles_passthrough";

    internal const string DrawingAgainPng = "drawing-again.png";

    internal const string DrawingKeepsTheFocusedWindow = "drawing_keeps_the_focused_window";

    internal const string DrawingStaysOnScreen = "drawing_stays_on_screen";

    internal const string DrawTakesInputBackInPassthrough = "draw_takes_input_back_in_passthrough";

    internal const string KeysReachTheTerminal = "keys_reach_the_terminal";

    internal const string Passthrough = "--passthrough";

    internal const string PassthroughChipClose = "passthrough-chip:close";

    internal const string PassthroughChipDraw = "passthrough-chip:draw";

    internal const string PassthroughClickFocusesTheWindowBelow = "passthrough_click_focuses_the_window_below";

    internal const string PassThroughGivesInputBack = "pass_through_gives_input_back";

    internal const string PassthroughJson = "passthrough.json";

    internal const string PassthroughKeepsTheDrawing = "passthrough_keeps_the_drawing";

    internal const string ShownInPassthroughPng = "shown-in-passthrough.png";

    internal const string TokenNamesPassthrough = "Passthrough";

    internal const string TypedThroughPassthrough = "typed-through-passthrough";
}
