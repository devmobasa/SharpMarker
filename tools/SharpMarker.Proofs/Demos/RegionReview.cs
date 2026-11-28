using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Region review, native-pixel trimming, both destinations and board insertion in an owned compositor.</summary>
internal static class RegionReview
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.CaptureReview,
        "Review a region, trim it, toggle drawings and deliver or insert it.", [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.DesktopPng )
            .ConfigureAwait( false );

        var folder = Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;

        var config = overlay.Config( ProtocolNames.ReviewJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [ToolingTokens.PropertyNames.CopyToClipboard] = false,
                    [ToolingTokens.PropertyNames.AllowPortalFallback] = false,
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = folder,
                    [PropertyNames.FilenameTemplate] = "region"
                }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.R )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 320\ndown\nmove 500 350\nmove 650 320\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Committed ink", cancellation: cancellation )
            .ConfigureAwait( false );

        await Screenshots( overlay, app, folder, cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Select( )
        {
            await overlay
                .Palette( "interactive" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => snapshot
                                                .Nodes( PropertyNames.RegionPicker )
                                                .Any( ) &&
                                            snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is JsonObject, "The frozen region picker",
                cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Point( "warp 180 220\ndown\nmove 800 520\nup\nwarp 1000 600", cancellation )
                .ConfigureAwait( false );

            return await app
                .SnapshotUntil( snapshot => snapshot
                    .Nodes( PropertyNames.ReviewImage )
                    .Any( ), "The region review card", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        var review = await Select( )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.ReviewRawUiJson, review.Ui );
        Proof.Require( review
            .Nodes( PropertyNames.ReviewIncludeDrawings )
            .Any( ), "Review must offer Include drawings" );

        await OwnedOverlay
            .WaitAsync( async ( ) =>
            {
                using var frame = Png.Load( await overlay
                    .Screenshot( ProtocolNames.ReviewDefaultPng )
                    .ConfigureAwait( false ) );

                var pixel = Png.Pixel( frame, 450, 260 );

                return pixel is { R: > 200, G: < 100, B: < 100 };
            }, app.Process, "The initially included ink reaching the compositor", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.D )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.ReviewRawPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        var rawPath = Path.Combine( folder, PathNames.Region2Png );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( rawPath ), app.Process, "The raw crop", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.ReviewImage )
                .Any( ), "Successful Save closing review", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( rawPath, Path.Combine( options.Output, PathNames.RawPng ), overwrite: true );

        await Select( )
            .ConfigureAwait( false );

        await overlay
            .Key( CliOptions.CliOptionsM, "ctrl", CliOptions.CliOptionsM, "alt", CliOptions.K, "Right",
                CliOptions.M, "alt", CliOptions.K, "Up", CliOptions.M, "ctrl" )
            .ConfigureAwait( false );

        var trimmed = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.ReviewLabel )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( )
                                  ?.StartsWith( "619 × 299", StringComparison.Ordinal ) ==
                              true ), "The trimmed native size", cancellation: cancellation )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.ReviewTrimmedUiJson, trimmed.Ui );
        await overlay
            .Screenshot( ProtocolNames.ReviewDrawingsTrimmedPng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var bothPath = Path.Combine( folder, PathNames.Region3Png );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( bothPath ), app.Process, "Both saving the crop", cancellation: cancellation )
            .ConfigureAwait( false );

        byte[]? clipboard = null;
        await OwnedOverlay
            .WaitAsync( async ( ) => (clipboard = await overlay
                .ClipboardRead( FormatNames.ImagePng )
                .ConfigureAwait( false )) is not null, app.Process, "Both copying despite copyToClipboard=false", cancellation: cancellation )
            .ConfigureAwait( false );

        await File
            .WriteAllBytesAsync( Path.Combine( options.Output, PathNames.ClipboardPng ), clipboard!, cancellation )
            .ConfigureAwait( false );

        File.Copy( bothPath, Path.Combine( options.Output, PathNames.BothPng ), overwrite: true );
        using var both = Png.Load( bothPath );
        using var copied = Png.Load( Path.Combine( options.Output, PathNames.ClipboardPng ) );
        using var raw = Png.Load( rawPath );
        using var rawTrim = Png.Crop( raw, new( 1, 0, 620, 299 ) );
        Proof.Require( (both.Width, both.Height) == (619, 299), "Trim must remove exactly one column and row" );
        Proof.Require( Png.DifferenceBounds( both, copied ) is null, "Copy and file must have identical pixels" );
        Proof.Require( Png.DifferenceBounds( rawTrim, both ) is not null, "Include drawings must change the captured ink" );
        await app
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.ReviewImage )
                .Any( ), "Both completing", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !app.Process.HasExited, "Region review delivery must keep the overlay open" );

        await Select( )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Right, "ctrl", "alt" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.B )
            .ConfigureAwait( false );

        var board = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 2, "Board inserting one image beside the ink", cancellation: cancellation )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.BoardSessionJson, board.Session );
        await overlay
            .Screenshot( ProtocolNames.BoardPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Undo removing only the inserted capture", cancellation: cancellation )
            .ConfigureAwait( false );

        await Select( )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var canceled = await app
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.ReviewImage )
                .Any( ), "Cancel closing review", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( canceled.Shapes.Count == 1 &&
                       Directory.GetFiles( folder )
                           .Length ==
                       4, "Cancel must neither insert nor save" );

        await BoardRegion( overlay, app, folder, cancellation )
            .ConfigureAwait( false );

        await Select( )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.ReviewCard] = true,
            [ProtocolNames.DefaultDrawingsIncluded] = true,
            [ProtocolNames.FullAndReviewedRegionIncludeInkWithoutUi] = true,
            [ProtocolNames.RegionShortcutReviewsByDefault] = true,
            [ProtocolNames.InteractivePaletteSearchOpensReview] = true,
            [ProtocolNames.BoardRegionMatchesCanvas] = true,
            [ProtocolNames.BoardReviewOpens] = true,
            [ProtocolNames.TrimmedSize] = "619x299",
            [ProtocolNames.DrawingsChangePixels] = true,
            [ProtocolNames.BothIgnoresCopyDefault] = true,
            [ProtocolNames.ClipboardEqualsFile] = true,
            [ProtocolNames.BoardIsOneUndoStep] = true,
            [ProtocolNames.CancelHasNoDelivery] = true
        };
    }

    private static async Task BoardRegion( OwnedOverlay overlay, OverlayApp app, string folder, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Whiteboard" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "An empty whiteboard", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 320\ndown\nmove 500 350\nmove 650 320\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Committed board ink", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.BoardBeforeRegionPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.RegionPicker )
                                            .Any( ) &&
                                        snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is JsonObject, "The board's region picker",
            cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 180 220\ndown\nmove 800 520\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.ReviewImage )
                .Any( ), "The board region review", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        var path = Path.Combine( folder, PathNames.Region4Png );
        await app
            .SnapshotUntil( snapshot => snapshot
                .Ui.OfType<JsonObject>( )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.SavedRegion4Png ), "The saved board region", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( path, Path.Combine( overlay.Output, PathNames.BoardRegionPng ), overwrite: true );
        using var before = Png.Load( Path.Combine( overlay.Output, PathNames.BoardBeforeRegionPng ) );
        using var expected = Png.Crop( before, new( 180, 220, 800, 520 ) );
        using var actual = Png.Load( path );
        Proof.Require( Png.DifferenceBounds( expected, actual ) is null, "The board region must match its canvas, including the ink and background" );
    }

    private static async Task Screenshots( OwnedOverlay overlay, OverlayApp app, string folder, CancellationToken cancellation )
    {
        async Task Saved( string path )
        {
            await app
                .SnapshotUntil( snapshot => snapshot
                    .Ui.OfType<JsonObject>( )
                    .Any( node => node[PropertyNames.Label]
                                      ?.GetValue<string>( ) ==
                                  "Saved " + Path.GetFileName( path ) ), "The saved screenshot", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        var fullPath = Path.Combine( folder, PathNames.RegionPng );
        await Saved( fullPath )
            .ConfigureAwait( false );

        File.Copy( fullPath, Path.Combine( overlay.Output, PathNames.FullPng ), overwrite: true );
        using var full = Png.Load( fullPath );
        using var desktop = Png.Load( Path.Combine( overlay.Output, PathNames.DesktopPng ) );
        var changed = Png.DifferenceBounds( desktop, full );
        Proof.Require( changed is { Left: >= 295, Top: >= 315, Right: <= 655, Bottom: <= 355 },
            "Only the committed stroke may differ from the desktop; toolbar and other UI must be excluded" );

        await overlay
            .Chord( PropertyNames.S, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.RegionPicker )
                                            .Any( ) &&
                                        snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is JsonObject, "The region picker",
            cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 180 220\ndown\nmove 800 520\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.ReviewImage )
                .Any( ), "The region shortcut's review", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        var regionPath = Path.Combine( folder, PathNames.Region1Png );
        await Saved( regionPath )
            .ConfigureAwait( false );

        File.Copy( regionPath, Path.Combine( overlay.Output, PathNames.ReviewedRegionPng ), overwrite: true );
        using var region = Png.Load( regionPath );
        using var expected = Png.Crop( full, new( 180, 220, 800, 520 ) );
        Proof.Require( Png.DifferenceBounds( expected, region ) is null, "The reviewed region must include the same committed ink at its native position" );
    }
}
