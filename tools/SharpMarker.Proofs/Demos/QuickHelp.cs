using System.Text.Json.Nodes;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static class QuickHelp
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.QuickHelp, "Toggle the compact help card with actual configured keys.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.QuickHelpJson,
            new JsonObject
            {
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard", [PropertyNames.FloatingBadgeAlways] = true },
                [PropertyNames.InputHud] = new JsonObject { [PropertyNames.Enabled] = true, [PropertyNames.DisplayMs] = 5000 },
                [PropertyNames.Drawing] = new JsonObject { [PropertyNames.SmoothingPasses] = 3 },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                {
                    [CommandIds.ToolPen] = new JsonArray( "Ctrl+Alt+J" ),
                    [CommandIds.PresentToggleQuickHelp] = new JsonArray( "Shift+F1", "Ctrl+Alt+ArrowDown" ),
                    [CommandIds.BoardsDuplicateBoard] = new JsonArray( "Ctrl+Alt+L" ),
                    [CommandIds.PresentToggleFloatingBadge] = new JsonArray( "Ctrl+Alt+B" ),
                    [CommandIds.PresentToggleStatusBar] = new JsonArray( "Ctrl+Alt+ArrowRight" )
                }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F1, "shift" )
            .ConfigureAwait( false );

        var card = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.HelpTitle )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.QuickHelp ), "Quick help opening", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( card
            .Nodes( PropertyNames.HelpRow )
            .Any( node => node[PropertyNames.Label]
                              ?.GetValue<string>( ) ==
                          TokenNames.PenTool ), "Quick help must list the pen" );

        await overlay
            .Screenshot( ProtocolNames.QuickHelpPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Down, "ctrl", "alt" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.HelpPanel )
                .Any( ), "Rebound navigation key closing quick help", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Down, "ctrl", "alt" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.HelpPanel )
                .Any( ), "Rebound navigation key opening quick help", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.HelpPanel )
                .Any( ), "Escape closing quick help", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Quick help" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.HelpPanel )
                .Any( ), "Palette opening quick help", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F1 )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.HelpTitle )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.KeyboardHelp ), "Switching to full help", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.FullHelpPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var repeats = await GaugeShortcuts( overlay, app, cancellation )
            .ConfigureAwait( false );

        await PenFeelRepeats( overlay, app, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F1, "shift" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.M, "ctrl", "shift" )
            .ConfigureAwait( false );

        var hidden = await app
            .SnapshotUntil( snapshot => snapshot
                                            .State[PropertyNames.ChromeMode]
                                            ?.GetValue<string>( ) ==
                                        TokenNames.Presenter &&
                                        !snapshot
                                            .Nodes( PropertyNames.HelpPanel )
                                            .Any( ), "Presenter closing quick help", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( hidden.Shapes.Count == 0, "Help interactions must not draw" );
        await overlay
            .Screenshot( ProtocolNames.PresenterPng )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.ReboundConfigurationRendered] = true,
            [ProtocolNames.NavigationKeyToggles] = true,
            [ProtocolNames.RefusedShortcutsPreserveGauge] = true,
            [ProtocolNames.PeekRefusalPreservesGauge] = true,
            [ProtocolNames.HeldShortcutRepeatCounts] = repeats,
            [ProtocolNames.ControlNavigationKeepsRepeats] = true,
            [ProtocolNames.EscapeDismisses] = true,
            [ProtocolNames.PaletteOpens] = true,
            [ProtocolNames.FullHelpSwitches] = true,
            [ProtocolNames.PresenterHides] = true,
            [ProtocolNames.NoShapes] = true
        };
    }

    private static async Task PenFeelRepeats( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var before = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( before
                           .Session[PropertyNames.Tools]?[PropertyNames.SmoothingPasses]
                           ?.GetValue<int>( ) ==
                       3, "Start at Medium smoothing" );

        var chip = OwnedOverlay.Center( before
            .Nodes( PropertyNames.ToolbarPenFeel )
            .Single( ) );

        await overlay
            .Point( $"warp {chip.X} {chip.Y}\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.PenFeel )
                .Any( ), "Pen feel navigation", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Key( CliOptions.CliOptionsM, "ctrl", CliOptions.CliOptionsM, "alt", CliOptions.P, "Right",
                CliOptions.S, "1200", CliOptions.CliOptionsP, "Right", CliOptions.M, "alt",
                CliOptions.M, "ctrl" )
            .ConfigureAwait( false );

        var adjusted = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( adjusted
                           .Nodes( PropertyNames.PenFeel )
                           .Any( ) &&
                       adjusted
                           .Session[PropertyNames.Tools]?[PropertyNames.SmoothingPasses]
                           ?.GetValue<int>( ) ==
                       6, "A held navigation chord must keep adjusting smoothing despite its unrelated Status bar binding" );

        await overlay
            .Screenshot( ProtocolNames.PenFeelRepeatsPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );
    }

    private static async Task<JsonObject> GaugeShortcuts( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Chord( PropertyNames.J, "ctrl", "alt" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 400\ndown middle\nup middle", cancellation )
            .ConfigureAwait( false );

        var opened = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.RadialSize )
                .Any( ), "Opening the size gauge", cancellation: cancellation )
            .ConfigureAwait( false );

        var gauge = OwnedOverlay.Center( opened
            .Nodes( PropertyNames.RadialSize )
            .Single( ) );

        Proof.Require( opened
            .Nodes( PropertyNames.BoardBadge )
            .Any( ), "The badge must initially be visible" );

        await overlay
            .Point( $"warp {gauge.X} {gauge.Y}\ndown\nmove {gauge.X + 100} {gauge.Y + 40}", cancellation )
            .ConfigureAwait( false );

        var preview = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var fraction = preview
            .Nodes( PropertyNames.RadialSize )
            .Single( )[PropertyNames.Value]!.GetValue<float>( );

        var repeats = new JsonObject( );
        foreach ( var (key, label, modifiers) in new (string, string, string[])[]
                 {
                     ("F1", "Shift+F1", ["shift"]), ("l", "Ctrl+Alt+L", ["ctrl", "alt"]), ("F3", "F3", []), ("b", "Ctrl+Alt+B", ["ctrl", "alt"])
                 } )
        {
            await overlay
                .Key( [
                    .. modifiers.SelectMany( modifier => new[] { CliOptions.CliOptionsM, modifier } ), CliOptions.P, key, CliOptions.S, "1200",
                    CliOptions.CliOptionsP, key,
                    .. modifiers
                        .Reverse( )
                        .SelectMany( modifier => new[] { CliOptions.M, modifier } )
                ] )
                .ConfigureAwait( false );

            var refused = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            var counted = refused
                .Ui.OfType<JsonObject>( )
                .Where( node => node[PropertyNames.Key]
                                    ?.GetValue<string>( )
                                    .StartsWith( ProtocolNames.InputHud, StringComparison.Ordinal ) ==
                                true )
                .Select( node => node[PropertyNames.Label]
                    ?.GetValue<string>( ) )
                .FirstOrDefault( text => text?.StartsWith( label + " ×", StringComparison.Ordinal ) == true );

            Proof.Require( counted is not null && int.TryParse( counted[(label.Length + 2)..], out var count ) && count > 1,
                "The owned compositor must deliver repeats for " + label );

            repeats[label] = counted;
            Proof.Require( refused
                               .Nodes( PropertyNames.RadialSize )
                               .SingleOrDefault( )?[PropertyNames.Value]
                               ?.GetValue<float>( ) ==
                           fraction &&
                           !refused
                               .Nodes( PropertyNames.HelpPanel )
                               .Any( ) &&
                           !refused
                               .Nodes( PropertyNames.PeekStrip )
                               .Any( ), "A refused shortcut must keep the radial size preview" );

            if ( key == TokenNames.B )
            {
                Proof.Require( !refused
                    .Nodes( PropertyNames.BoardBadge )
                    .Any( ), "A held badge toggle must hide the badge just once" );
            }
        }

        await overlay
            .Screenshot( ProtocolNames.GaugeRefusalPng )
            .ConfigureAwait( false );

        await overlay
            .Point( $"move {gauge.X + 180} {gauge.Y + 184}\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 400\ndown middle\nup middle", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.RadialSize )
                                            .SingleOrDefault( )?[PropertyNames.Value]
                                            ?.GetValue<float>( ) >
                                        0.8f, "The continued drag committed its size", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        return repeats;
    }
}
