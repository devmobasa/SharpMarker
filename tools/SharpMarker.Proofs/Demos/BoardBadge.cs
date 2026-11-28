using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class BoardBadge
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.BoardBadge, "Show the current board/page in each corner, clear of chrome.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        foreach ( var corner in new[] { "TopLeft", "TopRight", "BottomLeft", "BottomRight" } )
        {
            var config = overlay.Config( corner + StorageNames.Json,
                new JsonObject
                {
                    [PropertyNames.Overlay] =
                        new JsonObject
                        {
                            [PropertyNames.DefaultMode] = "whiteboard",
                            [PropertyNames.ShowStatusBar] = false,
                            [PropertyNames.FloatingBadgePosition] = corner
                        },
                    [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                    [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                    {
                        [CommandIds.PresentToggleFloatingBadge] = new JsonArray( "Ctrl+Alt+B" ),
                        [CommandIds.BoardsDuplicateBoard] = new JsonArray( "Ctrl+Alt+J" )
                    }
                } );

            var app = await overlay
                .Launch( corner, [CliOptions.Active, CliOptions.Config, config], cancellation: cancellation )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => Label( snapshot ) == TokenNames.Board23WhiteboardPage11, "Initial board badge", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Palette( "New page" )
                .ConfigureAwait( false );

            var snapshot = await app
                .SnapshotUntil( snapshot => Label( snapshot ) == TokenNames.Board23WhiteboardPage22, "Updated page badge", cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( snapshot.Shapes.Count == 0, "Page navigation and badge commands must not draw" );
            await overlay
                .Screenshot( corner + StorageNames.Png )
                .ConfigureAwait( false );

            await overlay
                .Palette( "Floating board/page badge" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => Label( snapshot ) is null, "Badge toggle hiding it", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Palette( "Floating board/page badge" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => Label( snapshot ) is not null, "Badge toggle restoring it", cancellation: cancellation )
                .ConfigureAwait( false );

            if ( corner == TokenNames.TopLeft )
            {
                await Adjustments( overlay, app, cancellation )
                    .ConfigureAwait( false );
            }

            await DodgeAndPeek( overlay, app, corner, cancellation )
                .ConfigureAwait( false );

            await ZoomClearance( overlay, app, corner, cancellation )
                .ConfigureAwait( false );

            await overlay
                .Chord( PropertyNames.M, "ctrl", "shift" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => Label( snapshot ) is null &&
                                            snapshot
                                                .State[PropertyNames.ChromeMode]
                                                ?.GetValue<string>( ) ==
                                            TokenNames.Presenter, "Presenter hiding the badge", cancellation: cancellation )
                .ConfigureAwait( false );

            await app
                .Stop( HarnessSignal.Terminate )
                .ConfigureAwait( false );
        }

        return new JsonObject
        {
            [ProtocolNames.CornersRendered] = 4,
            [ProtocolNames.PageUpdates] = true,
            [ProtocolNames.ToggleRestores] = true,
            [ProtocolNames.PresenterHides] = true,
            [ProtocolNames.SliderDragsPreserved] = 2,
            [ProtocolNames.RadialDragPreserved] = true,
            [ProtocolNames.CornersDodgeAndReturn] = 4,
            [ProtocolNames.ZoomClearanceCorners] = 4,
            [ProtocolNames.PeekOwnsPresentationShortcuts] = true,
            [ProtocolNames.ShiftF1AfterPeekOpensQuickHelp] = true
        };
    }

    private static async Task DodgeAndPeek( OwnedOverlay overlay, OverlayApp app, string corner, CancellationToken cancellation )
    {
        var toolbar = corner == TokenNames.TopLeft;
        if ( !toolbar )
        {
            await overlay
                .Palette( "Toggle toolbar" )
                .ConfigureAwait( false );
        }

        await overlay
            .Palette( "Pen tool" )
            .ConfigureAwait( false );

        var home = await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.ToolbarToolsPanel )
                                            .Any( ) ==
                                        toolbar &&
                                        Label( snapshot ) is not null, "The badge ready to dodge", cancellation: cancellation )
            .ConfigureAwait( false );

        var badge = home
            .Nodes( PropertyNames.BoardBadge )
            .Single( );

        var (x, y) = OwnedOverlay.Center( badge );
        var left = badge[PropertyNames.Left]!.GetValue<float>( );
        var top = badge[PropertyNames.Top]!.GetValue<float>( );
        await overlay
            .Point( $"warp 600 400\ndown\nmove {x} {y}", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.BoardBadge )
                                            .Single( ) is var node &&
                                        (node[PropertyNames.Left]!.GetValue<float>( ) != left || node[PropertyNames.Top]!.GetValue<float>( ) != top),
                "The badge sliding aside at " + corner, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( corner + TokenNames.AsidePng )
            .ConfigureAwait( false );

        await overlay
            .Point( "up\nwarp 1270 400", cancellation )
            .ConfigureAwait( false );

        var returned = await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.BoardBadge )
                                            .Single( ) is var node &&
                                        node[PropertyNames.Left]!.GetValue<float>( ) == left &&
                                        node[PropertyNames.Top]!.GetValue<float>( ) == top, "The badge returning at " + corner, cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( returned.Shapes.Count == home.Shapes.Count + 1, "The badge takes no input and keeps the stroke" );
        if ( !toolbar )
        {
            await overlay
                .Palette( "Toggle toolbar" )
                .ConfigureAwait( false );
        }

        var held = overlay.Key( CliOptions.P, "F3", CliOptions.S, "800", CliOptions.CliOptionsM, "shift",
            CliOptions.K, "F1", CliOptions.M, "shift", CliOptions.CliOptionsM, "ctrl",
            CliOptions.CliOptionsM, "alt", CliOptions.K, "j", CliOptions.K, "b",
            CliOptions.M, "alt", CliOptions.M, "ctrl", CliOptions.S, "1800",
            CliOptions.CliOptionsP, "F3" );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.PeekStrip )
                .Any( ), "F3 owns the board peek", cancellation: cancellation )
            .ConfigureAwait( false );

        await held.ConfigureAwait( false );
        var ended = await app
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.PeekStrip )
                .Any( ), "F3 ends the peek", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( ended.Document[PropertyNames.Boards]!.AsArray( )
                           .Count ==
                       home.Document[PropertyNames.Boards]!.AsArray( )
                           .Count &&
                       ended.Shapes.Count == returned.Shapes.Count &&
                       !ended
                           .Nodes( PropertyNames.HelpPanel )
                           .Any( ) &&
                       Label( ended ) is not null, "Peek must consume presentation bindings without copying, opening help or hiding the badge" );

        await overlay
            .Chord( PropertyNames.F1, "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.HelpTitle )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.QuickHelp ), "Shift+F1 opens quick help after peek ends", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( corner + TokenNames.HelpPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );
    }

    private static async Task Adjustments( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Rectangle tool" )
            .ConfigureAwait( false );

        await overlay
            .Point( "drag 200 300 400 400", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Select tool" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        foreach ( var owner in new[] { ProtocolNames.ToolbarWidth, ProtocolNames.PropertiesWidth } )
        {
            if ( owner.StartsWith( "properties", StringComparison.Ordinal ) )
            {
                await overlay
                    .Palette( "selection properties" )
                    .ConfigureAwait( false );
            }

            var before = await app
                .SnapshotUntil( snapshot => snapshot
                    .Nodes( owner )
                    .Any( ), "The width slider " + owner, cancellation: cancellation )
                .ConfigureAwait( false );

            var node = before
                .Nodes( owner )
                .Single( );

            var left = node[PropertyNames.Left]!.GetValue<double>( );
            var width = node[PropertyNames.Right]!.GetValue<double>( ) - left;
            var (_, y) = OwnedOverlay.Center( node );
            var inline = owner.StartsWith( "properties", StringComparison.Ordinal );
            var start = ( int ) (left + width * (inline ? .6 : .25));
            var end = ( int ) (left + width * (inline ? .75 : .55));
            await overlay
                .Point( $"warp {start} {y}\ndown\nmove {end - 6} {y}", cancellation )
                .ConfigureAwait( false );

            await ToggleWhileHeld( overlay, app, before, owner, cancellation )
                .ConfigureAwait( false );

            await overlay
                .Point( $"move {end} {y}\nup", cancellation )
                .ConfigureAwait( false );

            var committed = await app
                .SnapshotUntil( snapshot => Undo( snapshot ) == Undo( before ) + 1, "One committed slider adjustment", cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( Width( committed ) != Width( before ), "The continued slider drag must change the selected rectangle" );
            await overlay
                .Chord( PropertyNames.Z, "ctrl" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => Width( snapshot ) == Width( before ), "Undo restores the slider adjustment", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        await overlay
            .Point( "warp 640 400", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Radial menu" )
            .ConfigureAwait( false );

        var radial = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.RadialSize )
                .Any( ), "The radial size gauge", cancellation: cancellation )
            .ConfigureAwait( false );

        var gauge = OwnedOverlay.Center( radial
            .Nodes( PropertyNames.RadialSize )
            .Single( ) );

        await overlay
            .Point( $"warp {gauge.X} {gauge.Y}\ndown\nmove {gauge.X + 100} {gauge.Y + 40}", cancellation )
            .ConfigureAwait( false );

        await ToggleWhileHeld( overlay, app, radial, ProtocolNames.RadialSize, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( $"move {gauge.X + 180} {gauge.Y + 184}\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Undo( snapshot ) == Undo( radial ) + 1, "The continued radial drag commits once", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );
    }

    private static async Task ToggleWhileHeld( OwnedOverlay overlay, OverlayApp app, AppSnapshot committed, string control, CancellationToken cancellation )
    {
        var image = control.Replace( ':', '-' ) + StorageNames.Png;
        var before = await app
            .Snapshot( keep: ProtocolNames.Preview + image, cancellation: cancellation )
            .ConfigureAwait( false );

        var value = before
            .Nodes( control )
            .Single( )[PropertyNames.Value]!.GetValue<float>( );

        Proof.Require( value !=
                       committed
                           .Nodes( control )
                           .Single( )[PropertyNames.Value]!.GetValue<float>( ) &&
                       Width( before ) == Width( committed ) &&
                       Undo( before ) == Undo( committed ), "The adjustment must have a live, uncommitted preview" );

        foreach ( var visible in new[] { false, true } )
        {
            await overlay
                .Chord( PropertyNames.B, "ctrl", "alt" )
                .ConfigureAwait( false );

            var toggled = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( (Label( toggled ) is not null) == visible &&
                           toggled
                               .Nodes( control )
                               .Single( )[PropertyNames.Value]!.GetValue<float>( ) ==
                           value &&
                           Width( toggled ) == Width( committed ) &&
                           Undo( toggled ) == Undo( committed ), "The badge must toggle without losing the preview" );
        }

        await overlay
            .Screenshot( image )
            .ConfigureAwait( false );
    }

    private static int Undo( AppSnapshot snapshot ) => snapshot.State[PropertyNames.UndoSteps]!.GetValue<int>( );

    private static float Width( AppSnapshot snapshot ) => snapshot
        .Shapes.Single( )[ToolingTokens.PropertyNames.Style]![PropertyNames.Width]!.GetValue<float>( );

    private static string? Label( AppSnapshot snapshot ) => snapshot
        .Nodes( PropertyNames.BoardBadge )
        .SingleOrDefault( )?[PropertyNames.Label]
        ?.GetValue<string>( );
}
