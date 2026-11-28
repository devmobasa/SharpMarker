using System.Diagnostics;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The halo around ink set to auto in the owned compositor, over a desktop that is grey on its left half and black on its right. A thick
/// black stroke across both halves is rimmed in white along all of it over the live desktop, whose pixels the overlay does not know; once the
/// desktop is frozen, only along the black half, where black ink is hard to see; and with the halo turned off from the palette, nowhere. The
/// ink itself stays black throughout.
/// </summary>
internal static class StrokeHalo
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.StrokeHalo,
        "Rim ink where it is hard to see over a frozen desktop, everywhere live.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 1280;

    private const int Height = 800;

    /// <summary>The stroke runs along this row, 20 wide, so its rim lies from 10 to 14 pixels above and below it.</summary>
    private const int Row = 400;

    private const int Rim = Row - 12;

    private static readonly SKColor Grey = new( 128, 128, 128 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        var viewer = await ShowDesktop( overlay, cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.HaloJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Drawing] =
                    new JsonObject { [PropertyNames.DefaultColor] = "black", [PropertyNames.DefaultThickness] = 20, [PropertyNames.StrokeHalo] = "auto" },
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

        await overlay
            .Point( $"warp 200 {Row}\ndown\nmove 640 {Row}\nmove 1080 {Row}\nup\nwarp 1270 700", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "The stroke across both halves" )
            .ConfigureAwait( false );

        var live = await Sample( overlay, ProtocolNames.LivePng )
            .ConfigureAwait( false );

        Proof.Require( live is { GreyShare: > 0.95, BlackShare: > 0.95 }, $"Live, the rim must run along all of the stroke, found {live}" );
        Proof.Require( Dark( live.Ink ), $"The ink stays black, found {live.Ink}" );

        await overlay
            .Chord( PropertyNames.F, "ctrl", "shift" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                     ?.GetValue<bool>( ) ==
                                 true, "A verified freeze" )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var frozen = await Sample( overlay, ProtocolNames.FrozenPng )
            .ConfigureAwait( false );

        Proof.Require( Near( frozen.Grey, Grey ) && frozen.GreyShare == 0, $"Frozen, black reads on grey, so no rim there, found {frozen}" );
        Proof.Require( frozen.BlackShare > 0.95, $"Frozen, black is hard to see on black, so the rim stays there, found {frozen}" );

        await overlay
            .Palette( "halo around ink" )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var off = await Sample( overlay, LocalNames.OffPng )
            .ConfigureAwait( false );

        Proof.Require( Near( off.Grey, Grey ) && off is { GreyShare: 0, BlackShare: 0 }, $"Off, no rim anywhere, found {off}" );
        Proof.Require( Dark( off.Ink ), $"The ink stays black, found {off.Ink}" );
        viewer.Kill( );

        return new JsonObject
        {
            [LocalNames.LiveRimsEverywhere] = true,
            [LocalNames.FrozenRimsOnlyWhereFaint] = true,
            [LocalNames.PaletteTurnsItOff] = true,
            [LocalNames.InkUnchanged] = true
        };
    }

    /// <summary>A desktop of known pixels: an image grey on its left half and black on its right, filling the output in imv.</summary>
    private static async Task<Process> ShowDesktop( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var image = overlay.Private( "TMPDIR", LocalNames.HalvesPng );
        using ( var bitmap = new SKBitmap( Width, Height ) )
        {
            using var canvas = new SKCanvas( bitmap );
            canvas.Clear( SKColors.Black );
            using var paint = new SKPaint { Color = Grey };
            canvas.DrawRect( new SKRect( 0, 0, Width / 2, Height ), paint );
            using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
            await File
                .WriteAllBytesAsync( image, data.ToArray( ), cancellation )
                .ConfigureAwait( false );
        }

        var viewer = overlay.Spawn( [WidgetCommands.Imv, image], "image" );
        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                                         .Query( "clients" )
                                         .ConfigureAwait( false ))?.AsArray( )
                                     .Count >
                                     0, viewer, "The image window", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 800, cancellation )
            .ConfigureAwait( false );

        return viewer;
    }

    /// <summary>The share of the rim's row that is bright over the middle of each half, a pixel of the rim on each, and the ink's own.</summary>
    private sealed record Rims( SKColor Grey, SKColor Black, SKColor Ink, double GreyShare, double BlackShare );

    private static async Task<Rims> Sample( OwnedOverlay overlay, string name )
    {
        using var image = Png.Load( await overlay
            .Screenshot( name )
            .ConfigureAwait( false ) );

        return new( image.GetPixel( 400, Rim ), image.GetPixel( 880, Rim ), image.GetPixel( 400, Row ), Share( image, 220, 600 ), Share( image, 680, 1060 ) );
    }

    /// <summary>The share of the rim's row from <paramref name="left"/> to <paramref name="right"/> that is bright, as the white rim is.</summary>
    private static double Share( SKBitmap image, int left, int right ) =>
        Enumerable
            .Range( left, right - left )
            .Count( x => Bright( image.GetPixel( x, Rim ) ) ) /
        ( double ) (right - left);

    private static int Brightness( SKColor color ) => (color.Red + color.Green + color.Blue) / 3;

    private static bool Bright( SKColor color ) => Brightness( color ) > 170;

    private static bool Dark( SKColor color ) => Brightness( color ) < 40;

    private static bool Near( SKColor color, SKColor expected ) => Math.Abs( Brightness( color ) - Brightness( expected ) ) <= 12;
}

file static class LocalNames
{
    internal const string FrozenRimsOnlyWhereFaint = "frozen_rims_only_where_faint";

    internal const string HaloJson = "halo.json";

    internal const string HalvesPng = "halves.png";

    internal const string InkUnchanged = "ink_unchanged";

    internal const string LiveRimsEverywhere = "live_rims_everywhere";

    internal const string OffPng = "off.png";

    internal const string PaletteTurnsItOff = "palette_turns_it_off";
}
