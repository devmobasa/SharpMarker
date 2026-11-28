using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The input HUD on a whiteboard, turned on by the configuration. A chord and a click show as chips above the status line, and the
/// compositor's screenshot shows them drawn; once they have faded, with nothing else asking for a frame, their area is bare board again.
/// </summary>
internal static class InputHud
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.InputHud, "Show a chord and a click as HUD chips that fade.",
        [ProofOptions.AppOption], [], [], Run );

    /// <summary>The whiteboard's colour.</summary>
    private static readonly SKColor Board = new( 248, 249, 252 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 2 400", cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.HudJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.InputHud] = new JsonObject { [PropertyNames.Enabled] = true, [PropertyNames.DisplayMs] = 3000 },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 300\ndown\nup", cancellation )
            .ConfigureAwait( false );

        var shown = await app
            .SnapshotUntil( snapshot => Labels( snapshot )
                .SequenceEqual( ["Ctrl+Z", "Left click"] ), "The chord and the click as chips", cancellation: cancellation )
            .ConfigureAwait( false );

        var area = Bounds( shown );
        using ( var chips = Png.Load( await overlay
                   .Screenshot( LocalNames.ChipsPng )
                   .ConfigureAwait( false ) ) )
        {
            Proof.Require( Png.CountNotColor( chips, area, Board ) > area.Width * area.Height / 2, "The chips must be drawn where the HUD places them" );
        }

        // No snapshot asks for a frame meanwhile: the fade repaints on the HUD's own deadlines, as on an idle desktop.
        await Task
            .Delay( 3000 + 350 + 600, cancellation )
            .ConfigureAwait( false );

        using ( var faded = Png.Load( await overlay
                   .Screenshot( LocalNames.FadedPng )
                   .ConfigureAwait( false ) ) )
        {
            Proof.Require( Png.CountNotColor( faded, area, Board ) == 0, "Once faded, the chips' area must be bare board, painted without being asked" );
        }

        var idle = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Labels( idle )
            .Any( ), "Once faded, no chip may remain" );

        return new JsonObject { [LocalNames.ChordAndClickShown] = true, [LocalNames.ChipsDrawn] = true, [LocalNames.ChipsFadeOut] = true };
    }

    private static JsonObject[] Chips( AppSnapshot snapshot ) =>
    [
        .. snapshot
            .Ui.OfType<JsonObject>( )
            .Where( node => node[PropertyNames.Key]
                                ?.GetValue<string>( )
                                .StartsWith( ProtocolNames.InputHud, StringComparison.Ordinal ) ==
                            true )
    ];

    private static string[] Labels( AppSnapshot snapshot ) =>
    [
        .. Chips( snapshot )
            .Select( node => node[PropertyNames.Label]
                                 ?.GetValue<string>( ) ??
                             "" )
    ];

    private static SKRectI Bounds( AppSnapshot snapshot )
    {
        var nodes = Chips( snapshot );

        return new( ( int ) nodes.Min( node => node[PropertyNames.Left]!.GetValue<float>( ) ),
            ( int ) nodes.Min( node => node[PropertyNames.Top]!.GetValue<float>( ) ),
            ( int ) nodes.Max( node => node[PropertyNames.Right]!.GetValue<float>( ) ),
            ( int ) nodes.Max( node => node[PropertyNames.Bottom]!.GetValue<float>( ) ) );
    }
}

file static class LocalNames
{
    internal const string ChipsDrawn = "chips_drawn";

    internal const string ChipsFadeOut = "chips_fade_out";

    internal const string ChipsPng = "chips.png";

    internal const string ChordAndClickShown = "chord_and_click_shown";

    internal const string FadedPng = "faded.png";

    internal const string HudJson = "hud.json";

    internal const string InputHud = "input-hud";
}
