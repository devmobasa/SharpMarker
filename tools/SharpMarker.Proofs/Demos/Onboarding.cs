using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The first-run tour on a new profile, then the shortcut tips. The card shows at once on a whiteboard; a stroke and Ctrl+Z, Next, the
/// right-click menu, the palette and help each take it a step on. Escape hides the overlay and the next run resumes at the final cards.
/// After Done, three Undos from the toolbar suggest Ctrl+Z, which Got it ends for good. A profile
/// with a session from before the tour counts as toured.
/// </summary>
internal static class Onboarding
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "onboarding", "Walk the first-run tour, then get a shortcut tip.", [ProofOptions.AppOption],
        [], [], Run );

    /// <summary>The whiteboard's colour.</summary>
    private static readonly SKColor Board = new( 248, 249, 252 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        // The harness marks every profile toured; this one is new.
        var saved = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME,
            Path.Combine( ConfigTokens.PathNames.Wayscriber, ConfigTokens.PathNames.OnboardingJson ) );

        File.Delete( saved );
        var config = overlay.Config( ProtocolNames.TourJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" }
            } );

        string[] arguments = [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config];
        await overlay
            .Point( "warp 640 700", cancellation )
            .ConfigureAwait( false );

        var tour = await overlay
            .Launch( "tour", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var first = await tour
            .SnapshotUntil( snapshot => Eyebrow( snapshot ) == TokenNames.Tour1Of5, "The tour card on a new profile", cancellation: cancellation )
            .ConfigureAwait( false );

        var card = Box( first
            .Nodes( PropertyNames.Tour )
            .Single( ) );

        using ( var shown = Png.Load( await overlay
                   .Screenshot( ProtocolNames.CardPng )
                   .ConfigureAwait( false ) ) )
        {
            Proof.Require( Png.CountNotColor( shown, card, Board ) > card.Width * card.Height / 2, "The card must be drawn where its node is" );
        }

        await overlay
            .Point( "warp 300 500\ndown\nmove 360 540\nmove 420 560\nup\nwarp 640 700", cancellation )
            .ConfigureAwait( false );

        await tour
            .SnapshotUntil( snapshot => Done( snapshot, 0 ), "A stroke checks off the first task", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var colour = await tour
            .SnapshotUntil( snapshot => Eyebrow( snapshot ) == TokenNames.Tour2Of5, "Undo finishing the first step", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.Step2Png )
            .ConfigureAwait( false );

        await overlay
            .Click( colour
                .Nodes( PropertyNames.TourNext )
                .Single( ), cancellation: cancellation )
            .ConfigureAwait( false );

        await tour
            .SnapshotUntil( snapshot => Eyebrow( snapshot ) == TokenNames.Tour3Of5, "Next passing the colour step", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "click 640 500 right", cancellation )
            .ConfigureAwait( false );

        await tour
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.Tour )
                .Any( ), "The card hiding under the menu", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await tour
            .SnapshotUntil( snapshot => Eyebrow( snapshot ) == TokenNames.Tour4Of5, "The menu finishing its step", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F1 )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F1 )
            .ConfigureAwait( false );

        await tour
            .SnapshotUntil( snapshot => Eyebrow( snapshot ) == TokenNames.Tour5Of5, "The palette and help finishing their step", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.Step5Png )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        Proof.Require( await tour
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0, "Escape must hide the overlay and end the run" );

        Proof.Require( Saved( saved )[PropertyNames.Tour]
                           ?.GetValue<string>( ) ==
                       TokenNames.Pending, "Hiding on the last drawing step must leave the final cards pending" );

        await CompleteSetup( overlay, arguments, cancellation )
            .ConfigureAwait( false );

        var tips = await overlay
            .Launch( "tips", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        // The state is read off the owner thread; by now it has long arrived.
        await Task
            .Delay( 500, cancellation )
            .ConfigureAwait( false );

        Proof.Require( !(await tips
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.Tour )
            .Any( ), "A finished tour must not show again" );

        for ( var run = 0; run < 3; run++ )
        {
            await overlay
                .Point( $"warp {300 + run * 150} 500\ndown\nmove {360 + run * 150} 540\nup\nwarp 640 700", cancellation )
                .ConfigureAwait( false );

            var drawn = await tips
                .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "A stroke to undo", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Click( drawn
                    .Nodes( PropertyNames.ToolbarEditUndo )
                    .Single( ), cancellation: cancellation )
                .ConfigureAwait( false );

            await tips
                .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "The toolbar's Undo", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        var tip = await tips
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.ShortcutTipLabel )
                .Any( ), "Three toolbar Undos suggesting the key", cancellation: cancellation )
            .ConfigureAwait( false );

        var label = tip
            .Nodes( PropertyNames.ShortcutTipLabel )
            .Single( );

        Proof.Require( label[PropertyNames.Label]
                           ?.GetValue<string>( ) ==
                       TokenNames.TipCtrlZRunsUndo, "The tip must name Undo's key" );

        var area = Box( tip
            .Nodes( PropertyNames.ShortcutTip )
            .Single( ) );

        using ( var shown = Png.Load( await overlay
                   .Screenshot( ProtocolNames.TipPng )
                   .ConfigureAwait( false ) ) )
        {
            Proof.Require( Png.CountNotColor( shown, area, Board ) > area.Width * area.Height / 2, "The tip must be drawn where its node is" );
        }

        await overlay
            .Click( tip
                .Nodes( PropertyNames.ShortcutTipGotIt )
                .Single( ), cancellation: cancellation )
            .ConfigureAwait( false );

        await tips
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.ShortcutTip )
                .Any( ), "Got it closing the tip", cancellation: cancellation )
            .ConfigureAwait( false );

        // A stroke left in the session, so the next run finds a profile used before.
        await overlay
            .Point( "warp 300 300\ndown\nmove 360 340\nup\nwarp 640 700", cancellation )
            .ConfigureAwait( false );

        await tips
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "A stroke kept", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        Proof.Require( await tips
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0, "Escape must end the second run" );

        var acknowledged = Saved( saved );
        Proof.Require( acknowledged[PropertyNames.TipsAcknowledged]
                           ?.GetValue<bool>( ) ==
                       true &&
                       acknowledged[PropertyNames.TipsShown]
                           ?.GetValue<int>( ) ==
                       1, "Got it must end tips for good, after one shown" );

        File.Delete( saved );
        var existing = await overlay
            .Launch( "existing", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( saved ), existing.Process, "The tour's state written for a profile from before it", cancellation: cancellation )
            .ConfigureAwait( false );

        var known = await existing
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( known.Shapes.Count == 1 &&
                       !known
                           .Nodes( PropertyNames.Tour )
                           .Any( ) &&
                       Saved( saved )[PropertyNames.Tour]
                           ?.GetValue<string>( ) ==
                       TokenNames.Completed, "A profile with a session from before the tour must count as toured" );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        Proof.Require( await existing
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0, "Escape must end the third run" );

        return new JsonObject
        {
            [ProtocolNames.CardOnANewProfile] = true,
            [ProtocolNames.StepsGoOnByDoingThem] = true,
            [ProtocolNames.HidingReturnsToTheFinalCards] = true,
            [ProtocolNames.FinishedTourStaysFinished] = true,
            [ProtocolNames.TipAfterThreeToolbarRuns] = true,
            [ProtocolNames.GotItEndsTips] = true,
            [ProtocolNames.ExistingProfileCountsAsToured] = true
        };
    }

    private static async Task CompleteSetup( OwnedOverlay overlay, string[] arguments, CancellationToken cancellation )
    {
        var ready = await overlay
            .Launch( "ready", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await ready
            .SnapshotUntil( snapshot => snapshot.Nodes( PropertyNames.Tour ).Any( ), "The tour resumes at the final cards", cancellation: cancellation )
            .ConfigureAwait( false );

        // Space continues through optional desktop setup and closes the ready card.
        await overlay.Press( ConfigTokens.PropertyNames.Space );
        await overlay.Press( ConfigTokens.PropertyNames.Space );
        await ready
            .SnapshotUntil( snapshot => !snapshot.Nodes( PropertyNames.Tour ).Any( ), "Done closes the tour", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay.Press( ConfigTokens.PropertyNames.Escape );
        Proof.Require( await ready.Exit( ) == 0, "Escape must end the ready run" );
    }

    private static string? Eyebrow( AppSnapshot snapshot ) => snapshot
        .Nodes( PropertyNames.TourEyebrow )
        .SingleOrDefault( )?[PropertyNames.Label]
        ?.GetValue<string>( );

    private static bool Done( AppSnapshot snapshot, int task ) =>
        snapshot
            .Nodes( PropertyNames.TourTask + task )
            .SingleOrDefault( )?[PropertyNames.Value]
            ?.GetValue<float>( ) ==
        1;

    private static JsonNode Saved( string path ) => JsonNode.Parse( File.ReadAllText( path ) ) ?? throw new InvalidDataException( "Empty " + path );

    private static SKRectI Box( JsonObject node ) => new( ( int ) node[PropertyNames.Left]!.GetValue<float>( ),
        ( int ) node[PropertyNames.Top]!.GetValue<float>( ), ( int ) node[PropertyNames.Right]!.GetValue<float>( ),
        ( int ) node[PropertyNames.Bottom]!.GetValue<float>( ) );
}
