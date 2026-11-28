using System.Diagnostics;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Replay drawing on a whiteboard with three strokes. The palette's Replay drawing rewinds them at once, and the compositor's screenshots show
/// each coming back on the replay's own pace, with nothing else asking for a frame. A second replay stopped by Escape brings the whole
/// drawing back at once.
/// </summary>
internal static class HistoryPlayback
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.HistoryPlayback, "Replay a drawing step by step, then stop a replay with Escape.",
        [ProofOptions.AppOption], [], [], Run );

    /// <summary>The whiteboard's colour.</summary>
    private static readonly SKColor Board = new( 248, 249, 252 );

    private const int StepMs = 1000;

    /// <summary>Where each stroke is drawn, apart from the toolbar and from each other.</summary>
    private static readonly SKRectI[] Strokes = [new( 200, 300, 320, 380 ), new( 560, 300, 680, 380 ), new( 920, 300, 1040, 380 )];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PlaybackJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Drawing] = new JsonObject { [LocalNames.ReplayStepMs] = StepMs },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        foreach ( var stroke in Strokes )
        {
            await overlay
                .Point(
                    $"warp {stroke.Left + 10} {stroke.Top + 10}\ndown\nmove {stroke.MidX} {stroke.Bottom - 10}\nmove {stroke.Right - 10} " +
                    $"{stroke.Top + 10}\nup", cancellation )
                .ConfigureAwait( false );
        }

        await overlay
            .Point( "warp 640 600", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 3, "Three strokes drawn", cancellation: cancellation )
            .ConfigureAwait( false );

        await Shows( ProtocolNames.DrawnPng, 3 )
            .ConfigureAwait( false );

        // No snapshot asks for a frame from here on: each step paints on the replay's own deadline, as on an idle desktop.
        await overlay
            .Palette( "replay drawing" )
            .ConfigureAwait( false );

        var replay = Stopwatch.StartNew( );
        await At( replay, StepMs / 2 )
            .ConfigureAwait( false );

        await Shows( LocalNames.RewoundPng, 0 )
            .ConfigureAwait( false );

        await At( replay, StepMs * 3 / 2 )
            .ConfigureAwait( false );

        await Shows( LocalNames.OneStepPng, 1 )
            .ConfigureAwait( false );

        await At( replay, StepMs * 7 / 2 )
            .ConfigureAwait( false );

        await Shows( LocalNames.ReplayedPng, 3 )
            .ConfigureAwait( false );

        var replayed = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( replayed.Shapes.Count == 3 && replayed.State[PropertyNames.UndoSteps]!.GetValue<int>( ) == 3,
            "The replay must end with the three strokes and their three steps" );

        await overlay
            .Palette( "replay drawing" )
            .ConfigureAwait( false );

        var stopped = Stopwatch.StartNew( );
        await At( stopped, StepMs * 3 / 2 )
            .ConfigureAwait( false );

        await Shows( LocalNames.BeforeStopPng, 1 )
            .ConfigureAwait( false );

        // A replay is a view: the screen shows one stroke while the session keeps all three and their steps.
        var during = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( during.Shapes.Count == 3 && during.State[PropertyNames.UndoSteps]!.GetValue<int>( ) == 3,
            "The session must keep the whole drawing while a replay shows part of it" );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => await Drawn( LocalNames.StoppedPng )
                                         .ConfigureAwait( false ) ==
                                     3, app.Process, "Escape showing the drawing again", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( StepMs * 2, cancellation )
            .ConfigureAwait( false );

        await Shows( LocalNames.AfterStopPng, 3 )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.RewoundAtOnce] = true,
            [LocalNames.EachStepPaintedOnItsOwnDeadline] = true,
            [LocalNames.ReplayEndsWithTheDrawing] = true,
            [LocalNames.SessionWholeDuringReplay] = true,
            [LocalNames.EscapeStopsAndShowsTheDrawing] = true
        };

        // How many strokes a screenshot shows.
        async Task<int> Drawn( string name )
        {
            using var image = Png.Load( await overlay
                .Screenshot( name )
                .ConfigureAwait( false ) );

            return Strokes.Count( stroke => Png.CountNotColor( image, stroke, Board ) > 40 );
        }

        // The strokes the screenshot shows are the first ones, in the order drawn, and the rest are bare board.
        async Task Shows( string name, int count )
        {
            using var image = Png.Load( await overlay
                .Screenshot( name )
                .ConfigureAwait( false ) );

            for ( var index = 0; index < Strokes.Length; index++ )
            {
                var marked = Png.CountNotColor( image, Strokes[index], Board );
                Proof.Require( index < count ? marked > 40 : marked == 0,
                    $"{name}: stroke {index + 1} must be " + (index < count ? "drawn" : "bare") + $", found {marked} marked pixels" );
            }
        }

        async Task At( Stopwatch since, int milliseconds ) =>
            await Task
                .Delay( Math.Max( 0, milliseconds - ( int ) since.ElapsedMilliseconds ), cancellation )
                .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string AfterStopPng = "after-stop.png";

    internal const string BeforeStopPng = "before-stop.png";

    internal const string EachStepPaintedOnItsOwnDeadline = "each_step_painted_on_its_own_deadline";

    internal const string EscapeStopsAndShowsTheDrawing = "escape_stops_and_shows_the_drawing";

    internal const string HistoryPlayback = "history-playback";

    internal const string OneStepPng = "one-step.png";

    internal const string PlaybackJson = "playback.json";

    internal const string ReplayedPng = "replayed.png";

    internal const string ReplayEndsWithTheDrawing = "replay_ends_with_the_drawing";

    internal const string ReplayStepMs = "replayStepMs";

    internal const string RewoundAtOnce = "rewound_at_once";

    internal const string RewoundPng = "rewound.png";

    internal const string SessionWholeDuringReplay = "session_whole_during_replay";

    internal const string StoppedPng = "stopped.png";
}
