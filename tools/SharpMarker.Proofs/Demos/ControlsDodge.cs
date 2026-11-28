using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Controls that dodge, in the owned compositor, on a whiteboard. The pointer hovering just under the toolbar moves nothing. A stroke drawn
/// up into the toolbar's place slides the toolbar up out of its way while the button is held, so the ink shows where the toolbar was, and the
/// toolbar is reported where it shows; a colour clicked on it there, just after the stroke ends, is the pen's colour; and then the toolbar
/// comes back to where it rests.
/// </summary>
internal static class ControlsDodge
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.ControlsDodge, "Slide the toolbar aside from a stroke and back after it.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.DodgeJson,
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

        var rest = Toolbar( await Until( snapshot => Toolbar( snapshot ) is not null, "The toolbar" )
            .ConfigureAwait( false ) )!.Value;

        var x = ( int ) rest.MidX;

        await overlay
            .Point( $"warp {x} {( int ) rest.Bottom + 10}", cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );

        var hovered = Toolbar( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        Proof.Require( hovered == rest, $"A hovering pointer must move nothing, found {hovered} for {rest}" );

        var inside = ( int ) rest.Bottom - 10;
        await overlay
            .Point( $"warp {x} 450\ndown\nmove {x} 300\nmove {x} {inside}", cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );

        var aside = await app
            .Snapshot( "aside", cancellation )
            .ConfigureAwait( false );

        var moved = Toolbar( aside )!.Value;
        Proof.Require( moved.Bottom < inside - 40 && Math.Abs( moved.Left - rest.Left ) < 1,
            $"While the stroke is drawn the toolbar must be up out of its way, found {moved} for {rest}" );

        using ( var screen = Png.Load( await overlay
                   .Screenshot( LocalNames.AsidePng )
                   .ConfigureAwait( false ) ) )
        {
            var ink = screen.GetPixel( x, inside + 2 );
            Proof.Require( ink.Red + ink.Green + ink.Blue < 180, $"The whiteboard's black ink shows where the toolbar was, found {ink}" );
        }

        // Let go, and at once click red on the style row where it shows aside; the press holds the toolbar there until it is let go.
        // The style row's first swatch is red.
        var red = aside
            .Nodes( LocalNames.ToolbarSwatch0 )
            .Single( );

        var (redX, redY) = OwnedOverlay.Center( red );
        Proof.Require( redY < rest.Bottom && redY > 0, $"Red shows on the style row aside, at {redY}" );
        await overlay
            .Point( $"up\nwarp {redX} {redY}\ndown\nup\nwarp 1270 700", cancellation )
            .ConfigureAwait( false );

        var home = await Until( snapshot => Toolbar( snapshot ) == rest, "The toolbar back where it rests after the stroke" )
            .ConfigureAwait( false );

        Proof.Require( home.Shapes.Count == 1, "The stroke is kept, and the click on the toolbar drew nothing" );
        await overlay
            .Screenshot( LocalNames.HomePng )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 600\ndown\nmove 500 600\nup\nwarp 1270 700", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 2, "A stroke drawn after the click" )
            .ConfigureAwait( false );

        using ( var screen = Png.Load( await overlay
                   .Screenshot( LocalNames.RedPng )
                   .ConfigureAwait( false ) ) )
        {
            var ink = screen.GetPixel( 400, 600 );
            Proof.Require( ink is { Red: > 180, Green: < 100 }, $"Red, clicked on the toolbar where it showed aside, is the pen's colour, found {ink}" );
        }

        return new JsonObject
        {
            [LocalNames.HoverMovesNothing] = true,
            [LocalNames.StrokeSlidesToolbarAside] = true,
            [LocalNames.InkShowsWhereToolbarWas] = true,
            [LocalNames.ClickedWhereItShowsAside] = true,
            [LocalNames.ToolbarReturnsAfterStroke] = true
        };
    }

    /// <summary>The toolbar's area as the diagnostics report it, where it shows: the union of its nodes.</summary>
    internal static SKRect? Toolbar( AppSnapshot snapshot )
    {
        var nodes = snapshot
            .Ui.OfType<JsonObject>( )
            .Where( node => node[PropertyNames.Key]
                                ?.GetValue<string>( ) is { } key &&
                            key.StartsWith( "toolbar", StringComparison.Ordinal ) &&
                            !key.Contains( "tooltip", StringComparison.Ordinal ) )
            .ToArray( );

        if ( nodes.Length == 0 )
        {
            return null;
        }

        return new SKRect( nodes.Min( node => node[PropertyNames.Left]!.GetValue<float>( ) ), nodes.Min( node => node[PropertyNames.Top]!.GetValue<float>( ) ),
            nodes.Max( node => node[PropertyNames.Right]!.GetValue<float>( ) ), nodes.Max( node => node[PropertyNames.Bottom]!.GetValue<float>( ) ) );
    }
}

file static class LocalNames
{
    internal const string AsidePng = "aside.png";

    internal const string ClickedWhereItShowsAside = "clicked_where_it_shows_aside";

    internal const string DodgeJson = "dodge.json";

    internal const string HomePng = "home.png";

    internal const string HoverMovesNothing = "hover_moves_nothing";

    internal const string InkShowsWhereToolbarWas = "ink_shows_where_toolbar_was";

    internal const string RedPng = "red.png";

    internal const string StrokeSlidesToolbarAside = "stroke_slides_toolbar_aside";

    internal const string ToolbarReturnsAfterStroke = "toolbar_returns_after_stroke";

    internal const string ToolbarSwatch0 = "toolbar:swatch:0";
}
