using System.Diagnostics;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static class MonitorIme
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "monitor-ime",
        "Real input-method-v2 preedit and commit follow the product keyboard from TEST to SECOND.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1640;

    private const int SecondWidth = 1280;

    private const int SecondHeight = 1080;

    private const int SecondLeft = 1000;

    private const int SecondScale = 2;

    private const int FirstTextX = 300;

    private const int SecondTextX = SecondLeft + FirstTextX;

    private const int InputMethodSettleMilliseconds = 250;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        Proof.Require( options.Compositor != "kwin", "KWin's virtual backend has no input-method-v2 global." );
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, SecondWidth, SecondHeight, SecondLeft, scale: SecondScale, cancellation: cancellation )
            .ConfigureAwait( false );

        var binary = await HelperBuilder
            .Build( options.Root, Path.Combine( overlay.Output, "ime" ), HelperKind.Ime, cancellation )
            .ConfigureAwait( false );

        var ime = overlay.Spawn( [binary], "ime", new Dictionary<string, string> { [EnvironmentNames.WAYSCRIBEROWNEDPROBE] = "1" }, input: true );
        await OwnedOverlay
            .Wait( ( ) => overlay.Trace( "ime" ).Contains( "ready", StringComparison.Ordinal ), ime, "Owned input method",
            cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( "ime.json", new JsonObject
        {
            ["schemaVersion"] = 1,
            ["overlay"] = new JsonObject { ["defaultMode"] = "transparent", ["useSeveralMonitors"] = true },
            ["session"] = new JsonObject { ["save"] = false }
        } );

        var app = await overlay
            .Launch( "app", ["--active", "--verbose", "--config", config], cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps.FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        await Compose( overlay, app, ime, FirstTextX, "汉", "test", cancellation )
            .ConfigureAwait( false );

        await Compose( overlay, app, ime, SecondTextX, "字", "second", cancellation )
            .ConfigureAwait( false );

        overlay.Keep( "ime-trace.txt", JsonValue.Create( overlay.Trace( "ime" ) )! );

        return new JsonObject
        {
            ["preedit_on_both"] = true,
            ["committed_test"] = "汉",
            ["committed_second"] = "字",
            ["keyboard_output"] = MonitorSteps.ActiveOutput( await app.Snapshot( cancellation: cancellation ).ConfigureAwait( false ) )
        };
    }

    private static async Task Compose( OwnedOverlay overlay, OverlayApp app, Process ime, int x, string text, string name, CancellationToken cancellation )
    {
        await overlay
            .Gesture( $"move {x} 350\nsleep 900", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move {x} 350\ndown\nup", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await Task
            .Delay( InputMethodSettleMilliseconds, cancellation )
            .ConfigureAwait( false );

        await Send( ime, "preedit " + text, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( HasPreedit, "IME preedit on " + name, cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "preedit-" + name + ".png", cancellation )
            .ConfigureAwait( false );

        await Send( ime, text, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => !HasPreedit( snapshot ), "IME commit clears preedit", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( "Return" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Any( shape => shape["text"]?.GetValue<string>( ) == text ), "Stored IME text on " + name,
            cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "committed-" + name + ".png", cancellation )
            .ConfigureAwait( false );
    }

    private static bool HasPreedit( AppSnapshot snapshot ) => snapshot.Nodes( "text-preedit" ).Any( );

    private static async Task Send( Process ime, string command, CancellationToken cancellation )
    {
        await ime
            .StandardInput.WriteLineAsync( command.AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await ime
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );
    }
}
