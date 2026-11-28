using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Print colours on a blackboard in the owned compositor: white chalk and a yellow stroke. In Print the board shows as paper, the chalk as
/// black ink and the yellow as a darker gold of its own hue; the status line names the profile; a PDF saved meanwhile shows the same colours
/// as poppler renders it; and a click on the status segment shows the drawing as drawn again.
/// </summary>
internal static class ColorProfiles
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.ColorProfiles,
        "Show and export a blackboard in Print colours, then as drawn again.", [ProofOptions.AppOption], [], [], Run );

    private static readonly SKRectI Chalk = new( 200, 300, 360, 420 );

    private static readonly SKRectI Yellow = new( 600, 300, 760, 420 );

    /// <summary>A point of board that nothing covers.</summary>
    private static readonly SKPointI Board = new( 1000, 500 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var folder = Directory.CreateDirectory( overlay.Private( "TMPDIR", "saved" ) ).FullName;

        var config = overlay.Config( LocalNames.ColorsJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "blackboard" },
                [PropertyNames.Drawing] = new JsonObject { [PropertyNames.DefaultColor] = "white" },
                [PropertyNames.Capture] =
                    new JsonObject { [ToolingTokens.PropertyNames.ScreenshotDirectory] = folder, [PropertyNames.PdfFilenameTemplate] = "print" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        await Stroke( overlay, Chalk, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "The chalk stroke" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "colour: yellow" )
            .ConfigureAwait( false );

        await Stroke( overlay, Yellow, cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 2, "The yellow stroke" )
            .ConfigureAwait( false );

        var drawn = await Colors( overlay, ProtocolNames.DrawnPng )
            .ConfigureAwait( false );

        Proof.Require( Brightness( drawn.Board ) < 30 && Brightness( drawn.Chalk ) > 220, $"As drawn: a dark board and white chalk, found {drawn}" );

        await overlay
            .Palette( "print colours" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( LocalNames.StatusPartColors )
                .Any( ), "The status line naming Print colours" )
            .ConfigureAwait( false );

        var print = await Colors( overlay, LocalNames.PrintPng )
            .ConfigureAwait( false );

        Proof.Require( print.Board == new SKColor( 255, 255, 255 ), $"Print shows the board as paper, found {print.Board}" );
        Proof.Require( Brightness( print.Chalk ) < 40, $"Print shows the chalk as black ink, found {print.Chalk}" );
        Proof.Require( Gold( print.Yellow ) && Brightness( print.Yellow ) < Brightness( drawn.Yellow ) - 40,
            $"Print shows the yellow as a darker gold, found {print.Yellow} from {drawn.Yellow}" );

        // The export follows what is shown.
        await overlay
            .Palette( "save scene as pdf" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Ui.OfType<JsonObject>( )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              LocalNames.SavedPrintPdf ), "The saved toast naming print.pdf" )
            .ConfigureAwait( false );

        var pdf = Path.Combine( folder, LocalNames.PrintPdf );
        File.Copy( pdf, Path.Combine( options.Output, LocalNames.PrintPdf ), overwrite: true );
        await Poppler( pdf, Path.Combine( options.Output, PathNames.Page ), cancellation )
            .ConfigureAwait( false );

        using ( var page = Png.Load( Path.Combine( options.Output, LocalNames.Page1Png ) ) )
        {
            var printed = Read( page );
            Proof.Require( printed.Board == new SKColor( 255, 255, 255 ) && Brightness( printed.Chalk ) < 40 && Gold( printed.Yellow ),
                $"The PDF page shows paper, black ink and gold as the overlay did, found {printed}" );
        }

        // A click on the status segment shows the drawing as drawn.
        var segment = (await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false ))
            .Nodes( LocalNames.StatusPartColors )
            .Single( );

        var x = ( int ) MathF.Round( (segment[PropertyNames.Left]!.GetValue<float>( ) + segment[PropertyNames.Right]!.GetValue<float>( )) / 2 );
        var y = ( int ) MathF.Round( (segment[PropertyNames.Top]!.GetValue<float>( ) + segment[PropertyNames.Bottom]!.GetValue<float>( )) / 2 );
        await overlay
            .Point( $"warp {x} {y}\ndown\nup\nwarp {Board.X} {Board.Y - 100}", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
                .Nodes( LocalNames.StatusPartColors )
                .Any( ), "The status segment showing normal colours again" )
            .ConfigureAwait( false );

        var again = await Colors( overlay, LocalNames.DrawnAgainPng )
            .ConfigureAwait( false );

        Proof.Require( again.Board == drawn.Board && again.Chalk == drawn.Chalk && again.Yellow == drawn.Yellow,
            $"Normal colours show the drawing as at first, found {again} after {drawn}" );

        var shapes = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes.Count;

        Proof.Require( shapes == 2, "The profile changes no shape, found " + shapes );

        return new JsonObject
        {
            [LocalNames.PrintBoardPaper] = true,
            [LocalNames.PrintChalkBlack] = true,
            [LocalNames.PrintYellowDarkerGold] = true,
            [LocalNames.PdfFollowsPrint] = true,
            [LocalNames.StatusClickRestores] = true
        };
    }

    private static Task Stroke( OwnedOverlay overlay, SKRectI area, CancellationToken cancellation ) => overlay.Point(
        $"warp {area.Left + 10} {area.Top + 10}\ndown\nmove {area.MidX} {area.Bottom - 10}\nmove {area.Right - 10} {area.Top + 10}\nup\nwarp 1000 600",
        cancellation );

    private sealed record Sample( SKColor Board, SKColor Chalk, SKColor Yellow );

    private static async Task<Sample> Colors( OwnedOverlay overlay, string name )
    {
        using var image = Png.Load( await overlay
            .Screenshot( name )
            .ConfigureAwait( false ) );

        return Read( image );
    }

    /// <summary>The board, and the most saturated or brightest-against-the-board pixel of each stroke.</summary>
    private static Sample Read( SKBitmap image )
    {
        var board = image.GetPixel( Board.X, Board.Y );

        return new( board, Ink( image, Chalk, board ), Ink( image, Yellow, board ) );
    }

    private static SKColor Ink( SKBitmap image, SKRectI area, SKColor board )
    {
        var best = board;
        var distance = 0;
        for ( var y = area.Top; y < area.Bottom; y++ )
        {
            for ( var x = area.Left; x < area.Right; x++ )
            {
                var pixel = image.GetPixel( x, y );
                var away = Math.Abs( pixel.Red - board.Red ) + Math.Abs( pixel.Green - board.Green ) + Math.Abs( pixel.Blue - board.Blue );
                (best, distance) = away > distance ? (pixel, away) : (best, distance);
            }
        }

        return best;
    }

    private static int Brightness( SKColor color ) => (color.Red + color.Green + color.Blue) / 3;

    /// <summary>A yellow's hue: red over green over blue, with little blue.</summary>
    private static bool Gold( SKColor color ) => color.Red >= color.Green && color.Green > color.Blue + 40;

    private static async Task Poppler( string pdf, string prefix, CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( LocalNames.Pdftoppm, [CliOptions.R, "72", CliOptions.Png, pdf, prefix], timeout: TimeSpan.FromSeconds( 30 ), cancellation: cancellation,
                maxCharacters: 64 * 1024 )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "pdftoppm failed: " + result.Error + "\npdftoppm comes with poppler; check that it is installed." );
    }
}

file static class LocalNames
{
    internal const string ColorProfiles = "color-profiles";

    internal const string ColorsJson = "colors.json";

    internal const string DrawnAgainPng = "drawn-again.png";

    internal const string Page1Png = "page-1.png";

    internal const string PdfFollowsPrint = "pdf_follows_print";

    internal const string Pdftoppm = "pdftoppm";

    internal const string PrintBoardPaper = "print_board_paper";

    internal const string PrintChalkBlack = "print_chalk_black";

    internal const string PrintPdf = "print.pdf";

    internal const string PrintPng = "print.png";

    internal const string PrintYellowDarkerGold = "print_yellow_darker_gold";

    internal const string SavedPrintPdf = "Saved print.pdf";

    internal const string StatusClickRestores = "status_click_restores";

    internal const string StatusPartColors = "status-part:Colors";
}
