using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Measure mode over three tiled terminals in the owned compositor. A click measures the tall one, and the size matches the window's own size as
/// the compositor reports it; a drag measures a region; each measurement stays while the pointer rests over a window of another size; Escape
/// closes the ruler, which drew nothing and captured nothing.
/// </summary>
internal static class Measure
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "measure", "Measure a window and a region with M, against the compositor's geometry.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        // Three tiled terminals, so the windows' sizes differ from the screen's and from each other.
        foreach ( var name in new[] { ProtocolNames.TerminalA, ProtocolNames.TerminalB, LocalNames.TerminalC } )
        {
            var count = await Clients( overlay )
                .ConfigureAwait( false );

            var terminal = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], name, confined: true );
            await OwnedOverlay
                .WaitAsync( async ( ) => await Clients( overlay )
                                             .ConfigureAwait( false ) ==
                                         count + 1, terminal, "The " + name + " window", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var clients = (await overlay
                .Query( "clients" )
                .ConfigureAwait( false ))!
            .AsArray( )
            .OfType<JsonObject>( )
            .OrderBy( client => client[PropertyNames.At]![0]!.GetValue<int>( ) )
            .ToList( );

        var window = clients[0];
        var (x, y) = (window[PropertyNames.At]![0]!.GetValue<int>( ), window[PropertyNames.At]![1]!.GetValue<int>( ));
        var (width, height) = (window[PropertyNames.Size]![0]!.GetValue<int>( ), window[PropertyNames.Size]![1]!.GetValue<int>( ));

        // A window of another size, away from the drag below, to rest the pointer over once a measurement is made.
        var other = clients.FirstOrDefault( client =>
                        client[PropertyNames.Size]![0]!.GetValue<int>( ) != width || client[PropertyNames.Size]![1]!.GetValue<int>( ) != height ) ??
                    throw new ProofFailure( "The tiled terminals must not all be " + width + " × " + height );

        var (otherX, otherY) = (other[PropertyNames.At]![0]!.GetValue<int>( ) + other[PropertyNames.Size]![0]!.GetValue<int>( ) / 2,
            other[PropertyNames.At]![1]!.GetValue<int>( ) + other[PropertyNames.Size]![1]!.GetValue<int>( ) / 2);

        var config = overlay.Config( LocalNames.MeasureJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.M )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( LocalNames.Measure )
                .Any( ), "M opening the ruler" )
            .ConfigureAwait( false );

        // The windows arrive from hyprctl just after the ruler opens.
        await Task
            .Delay( 500, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( $"warp {x + width / 2} {y + height / 2}\ndown\nup", cancellation )
            .ConfigureAwait( false );

        var expected = $"{width} × {height}";
        await Until( snapshot => Size( snapshot ) == expected, "A click measuring the terminal at " + expected )
            .ConfigureAwait( false );

        await Persists( expected )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.WindowPng )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 100 100\ndown\nmove 300 250\nup", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Size( snapshot ) == LocalNames.Value200150, "A drag measuring 200 × 150" )
            .ConfigureAwait( false );

        await Persists( "200 × 150" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.RegionPng )
            .ConfigureAwait( false );

        // Over a window of another size, a measurement that was not kept would give way to that window's outline and size.
        async Task Persists( string size )
        {
            await overlay
                .Point( $"warp {otherX} {otherY}", cancellation )
                .ConfigureAwait( false );

            var rested = await Until( snapshot => snapshot
                                                      .State[LocalNames.PointerX]
                                                      ?.GetValue<float>( ) ==
                                                  otherX &&
                                                  snapshot
                                                      .State[LocalNames.PointerY]
                                                      ?.GetValue<float>( ) ==
                                                  otherY, "The pointer resting over the other window" )
                .ConfigureAwait( false );

            Proof.Require( Size( rested ) == size, "The measurement must stay " + size + " away from it, found " + Size( rested ) );
        }

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var closed = await Until( snapshot => !snapshot
                .Nodes( LocalNames.Measure )
                .Any( ), "Escape closing the ruler" )
            .ConfigureAwait( false );

        Proof.Require( closed.Shapes.Count == 0, "Measuring must draw nothing, found " + closed.Shapes.Count + " shapes" );
        Proof.Require( closed.State[PropertyNames.DesktopCaptures]!.GetValue<int>( ) == 0, "Measuring must capture nothing" );

        return new JsonObject
        {
            [LocalNames.WindowMeasured] = expected,
            [LocalNames.WindowMatchesCompositorGeometry] = true,
            [LocalNames.RegionMeasured] = "200 × 150",
            [LocalNames.EscapeCloses] = true,
            [LocalNames.NothingDrawnOrCaptured] = true
        };
    }

    private static async Task<int> Clients( OwnedOverlay overlay ) => ((await overlay
                                                                           .Query( "clients" )
                                                                           .ConfigureAwait( false ))?.AsArray( ) ??
                                                                       []).Count;

    private static string? Size( AppSnapshot snapshot ) => snapshot
        .Nodes( LocalNames.Measure )
        .SingleOrDefault( )?[PropertyNames.Label]
        ?.GetValue<string>( );
}

file static class LocalNames
{
    internal const string EscapeCloses = "escape_closes";

    internal const string Measure = "measure";

    internal const string MeasureJson = "measure.json";

    internal const string NothingDrawnOrCaptured = "nothing_drawn_or_captured";

    internal const string PointerX = "PointerX";

    internal const string PointerY = "PointerY";

    internal const string RegionMeasured = "region_measured";

    internal const string RegionPng = "region.png";

    internal const string TerminalC = "terminal-c";

    internal const string Value200150 = "200 × 150";

    internal const string WindowMatchesCompositorGeometry = "window_matches_compositor_geometry";

    internal const string WindowMeasured = "window_measured";

    internal const string WindowPng = "window.png";
}
