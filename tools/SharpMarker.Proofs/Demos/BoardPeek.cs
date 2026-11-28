using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Peek at boards in the owned compositor, on a whiteboard with two drawn pages and a blackboard. A tap of F3 opens the boards and pages
/// panel; F3 held shows the strip of every page, drawn over the board without moving what is under it; Right then chooses the blackboard and
/// letting go shows it; held again with nothing chosen, letting go changes nothing; and Down goes on into the panel.
/// </summary>
internal static class BoardPeek
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.BoardPeek, "Hold F3 for a strip of every page; let go to show the one chosen.",
        [ProofOptions.AppOption], [], [], Run );

    private static readonly SKRectI First = new( 200, 380, 420, 520 );

    private static readonly SKRectI Second = new( 700, 380, 920, 520 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PeekJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        // Two drawn whiteboard pages, then the second one shown.
        await Stroke( overlay, First, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "The first page's stroke" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.N, "ctrl", "alt" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 0, "A new page" )
            .ConfigureAwait( false );

        await Stroke( overlay, Second, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "The second page's stroke" )
            .ConfigureAwait( false );

        // A tap opens the panel, as F3 always has.
        await overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .Nodes( PropertyNames.BoardsPanel )
                                     .Any( ) &&
                                 !snapshot
                                     .Nodes( PropertyNames.PeekStrip )
                                     .Any( ), "A tap opening the panel" )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var before = await Until( snapshot => !snapshot
                .Nodes( PropertyNames.BoardsPanel )
                .Any( ), "The panel closed" )
            .ConfigureAwait( false );

        var plain = await overlay
            .Screenshot( ProtocolNames.BeforePng )
            .ConfigureAwait( false );

        // Every keyboard edge follows the previous observation, even when a screenshot is slow.
        var keyboard = await Spikes
            .HoldKeyboardDriver.Start( overlay, cancellation )
            .ConfigureAwait( false );

        try
        {
            await BoardPeekSteps
                .Run( keyboard.Send, async ( ) =>
                {
                    await Until( snapshot => snapshot
                                                 .Nodes( PropertyNames.PeekCard )
                                                 .Count( ) ==
                                             4, "The strip of every page while F3 is held" )
                        .ConfigureAwait( false );

                    await Task
                        .Delay( 400, cancellation )
                        .ConfigureAwait( false );

                    var shown = await overlay
                        .Screenshot( LocalNames.StripPng )
                        .ConfigureAwait( false );

                    var strip = await app
                        .Snapshot( "strip", cancellation )
                        .ConfigureAwait( false );

                    var area = Box( strip
                        .Nodes( PropertyNames.PeekStrip )
                        .Single( ) );

                    Proof.Require( area is { Top: 8, Bottom: < 260 }, "The strip must rest at the top of the output, found " + area );
                    Unmoved( plain, shown, area );
                }, async ( ) =>
                {
                    await Until( snapshot => Footer( snapshot )
                            .Contains( "Blackboard", StringComparison.Ordinal ), "Right choosing the blackboard" )
                        .ConfigureAwait( false );

                    await overlay
                        .Screenshot( LocalNames.ChosenPng )
                        .ConfigureAwait( false );
                }, cancellation )
                .ConfigureAwait( false );
        }
        finally
        {
            await keyboard
                .Finish( CancellationToken.None )
                .ConfigureAwait( false );
        }

        await Until( snapshot => Board( snapshot ) == TokenNames.Blackboard &&
                                 !snapshot
                                     .Nodes( PropertyNames.PeekStrip )
                                     .Any( ), "Letting go showing the blackboard" )
            .ConfigureAwait( false );

        // Held again with nothing chosen: letting go changes nothing.
        await overlay
            .Key( CliOptions.P, "F3", CliOptions.S, "900", CliOptions.CliOptionsP, "F3" )
            .ConfigureAwait( false );

        var unchanged = await Until( snapshot => !snapshot
                .Nodes( PropertyNames.PeekStrip )
                .Any( ), "The strip gone after letting go" )
            .ConfigureAwait( false );

        Proof.Require( Board( unchanged ) == TokenNames.Blackboard &&
                       !unchanged
                           .Nodes( PropertyNames.BoardsPanel )
                           .Any( ), "Letting go with nothing chosen changes nothing" );

        // Down goes on into the panel; letting go then leaves it open.
        await overlay
            .Key( CliOptions.P, "F3", CliOptions.S, "900", CliOptions.K, "Down",
                CliOptions.S, "200", CliOptions.CliOptionsP, "F3" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .Nodes( PropertyNames.BoardsPanel )
                                     .Any( ) &&
                                 !snapshot
                                     .Nodes( PropertyNames.PeekStrip )
                                     .Any( ), "Down opening the full panel" )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.TapOpensPanel] = true,
            [LocalNames.HoldShowsStrip] = true,
            [LocalNames.StripLeavesBoardUnmoved] = true,
            [LocalNames.ReleaseShowsChosen] = true,
            [LocalNames.ReleaseWithoutChoiceChangesNothing] = true,
            [LocalNames.DownContinuesIntoPanel] = true,
            [LocalNames.PagesBefore] = before.Document[ToolingTokens.PropertyNames.Scenes]!.AsArray( )
                .Count
        };
    }

    /// <summary>The strip is drawn where its node is, and the board below it is pixel for pixel what it was before: nothing moved.</summary>
    private static void Unmoved( string before, string during, SKRectI strip )
    {
        using var plain = Png.Load( before );
        using var peeking = Png.Load( during );
        Proof.Require( Png.Difference( plain, peeking, strip )
                           .Maximum >
                       60, "The strip must be drawn where its node is" );

        var below = new SKRectI( 0, strip.Bottom + 4, 1280, 740 );
        Proof.Require( Png.Difference( plain, peeking, below )
                           .Maximum ==
                       0, "Nothing under the strip may move: the board below it is unchanged" );
    }

    private static Task Stroke( OwnedOverlay overlay, SKRectI area, CancellationToken cancellation ) => overlay.Point(
        $"warp {area.Left} {area.Top}\ndown\nmove {area.MidX} {area.Bottom}\nmove {area.Right} {area.Top}\nup\nwarp 1270 600", cancellation );

    private static string? Board( AppSnapshot snapshot ) => snapshot
        .ActiveScene[PropertyNames.Board]
        ?.ToString( );

    private static string Footer( AppSnapshot snapshot ) => snapshot
                                                                .Nodes( PropertyNames.PeekFooter )
                                                                .SingleOrDefault( )?[PropertyNames.Label]
                                                                ?.GetValue<string>( ) ??
                                                            "";

    private static SKRectI Box( JsonObject node ) => new( ( int ) MathF.Floor( node[PropertyNames.Left]!.GetValue<float>( ) ),
        ( int ) MathF.Floor( node[PropertyNames.Top]!.GetValue<float>( ) ), ( int ) MathF.Ceiling( node[PropertyNames.Right]!.GetValue<float>( ) ),
        ( int ) MathF.Ceiling( node[PropertyNames.Bottom]!.GetValue<float>( ) ) );
}

file static class LocalNames
{
    internal const string ChosenPng = "chosen.png";

    internal const string DownContinuesIntoPanel = "down_continues_into_panel";

    internal const string HoldShowsStrip = "hold_shows_strip";

    internal const string PagesBefore = "pages_before";

    internal const string PeekJson = "peek.json";

    internal const string ReleaseShowsChosen = "release_shows_chosen";

    internal const string ReleaseWithoutChoiceChangesNothing = "release_without_choice_changes_nothing";

    internal const string StripLeavesBoardUnmoved = "strip_leaves_board_unmoved";

    internal const string StripPng = "strip.png";

    internal const string TapOpensPanel = "tap_opens_panel";
}
