using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Captures the full screen with the overlay suppressed, samples the whiteboard with the eyedropper, picks a region in the overlay over a
/// frozen frame of the transparent scene, and copies a screenshot to the clipboard while its delivery is held, proving the overlay is
/// restored and usable before delivery completes.
/// </summary>
internal static class Phase7Capture
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.Phase7Capture, "Capture screen, region and eyedropper; deliver while restored.",
        [ProofOptions.AppOption], [], [], Run );

    private const string Delivering = "Copying screenshot — closes when done";

    // Holds the delivery sink after acquisition until the proof releases it. Restoration must not wait for it.
    private const string HeldCopy = "#!/bin/sh\n: > \"$TMPDIR/copy-entered\"\n" +
                                    "while [ ! -f \"$TMPDIR/copy-release\" ]; do sleep .02; done\n" +
                                    "exec /usr/bin/wl-copy \"$@\"\n";

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 2 700", cancellation )
            .ConfigureAwait( false );

        var desktop = await overlay
            .Screenshot( ProtocolNames.DesktopBaselinePng )
            .ConfigureAwait( false );

        var captures = Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;

        var bin = Directory.CreateDirectory( Path.Combine( overlay.Nested.Root, PathNames.Bin ) ).FullName;

        overlay.Nested.Environment[ToolingTokens.PropertyNames.PATH] = bin + ":" + overlay.Nested.Environment[ToolingTokens.PropertyNames.PATH];
        var config = overlay.Config( ProtocolNames.CaptureJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [PropertyNames.RegionReview] = false,
                    [PropertyNames.IncludeDrawings] = false,
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = captures,
                    [PropertyNames.FilenameTemplate] = "capture",
                    [ToolingTokens.PropertyNames.AllowPortalFallback] = false
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            Path.Combine( overlay.Nested.Root, PathNames.CaptureWayscriber )
        ];

        var app = await overlay
            .Launch( "app", arguments, new Dictionary<string, string> { [ToolingTokens.EnvironmentNames.WAYLANDDEBUG] = "1" }, cancellation: cancellation )
            .ConfigureAwait( false );

        using var baseline = Png.Load( desktop );
        var capture = new Capture( overlay, app, captures, baseline, cancellation );
        await overlay
            .Screenshot( ProtocolNames.OverlayBeforeCapturePng )
            .ConfigureAwait( false );

        await capture
            .FullScreen( )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.OverlayRestoredPng )
            .ConfigureAwait( false );

        await capture
            .Eyedropper( )
            .ConfigureAwait( false );

        await capture
            .Region( )
            .ConfigureAwait( false );

        Script( Path.Combine( bin, PathNames.WlCopy ), HeldCopy );
        await capture
            .HeldClipboardDelivery( )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.FullEqualsPlainGrim] = true,
            [ProtocolNames.RegionPickedOverFrozenFrame] = true,
            [ProtocolNames.RegionEqualsDesktopCrop] = true,
            [ProtocolNames.RealPngClipboard] = true,
            [ProtocolNames.RestoredBeforeDeliveryCompleted] = true,
            [ProtocolNames.PaletteEscapeKeepsDelivery] = true,
            [ProtocolNames.DrawingWhileDeliveryBlocked] = true,
            [ProtocolNames.VisibleCancelChip] = true,
            [ProtocolNames.ClipboardOnlyExit] = 0,
            [ProtocolNames.PickerSamplesWhatIsShown] = true
        };
    }

    /// <summary>Writes a private executable that shadows a program on the compositor's PATH.</summary>
    private static void Script( string path, string text )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "The owned compositor runs on Linux." );
        }

        File.WriteAllText( path, text );
        File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
    }

    private static string? Key( JsonObject node ) => node[PropertyNames.Key]
        ?.GetValue<string>( );

    private static string? Label( JsonObject node ) => node[PropertyNames.Label]
        ?.GetValue<string>( );

    /// <summary>The application under test, the plain grim desktop and the capture steps.</summary>
    private sealed class Capture( OwnedOverlay overlay, OverlayApp app, string captures, SKBitmap baseline, CancellationToken cancellation )
    {
        private async Task<string> Saved( string name )
        {
            var path = Path.Combine( captures, name );
            await OwnedOverlay
                .Wait( ( ) => File.Exists( path ), app.Process, "The capture " + name, cancellation: cancellation )
                .ConfigureAwait( false );

            return path;
        }

        private async Task<IReadOnlyList<JsonObject>> Nodes( ) =>
        [
            .. (await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false )).Ui.OfType<JsonObject>( )
        ];

        private async Task Click( string key )
        {
            var (x, y) = OwnedOverlay.Center( (await Nodes( )
                .ConfigureAwait( false )).First( node => Key( node ) == key ) );

            await overlay
                .Point( $"move {x} {y}\ndown\nup", cancellation )
                .ConfigureAwait( false );
        }

        private Task Until( Func<IReadOnlyList<JsonObject>, bool> condition, string what ) => OwnedOverlay.WaitAsync( async ( ) => condition( await Nodes( )
            .ConfigureAwait( false ) ), app.Process, what, cancellation: cancellation );

        /// <summary>Ctrl+S saves the full screen; it must equal the plain grim desktop.</summary>
        public async Task FullScreen( )
        {
            await overlay
                .Chord( PropertyNames.S, "ctrl" )
                .ConfigureAwait( false );

            var full = await Saved( ProtocolNames.CapturePng )
                .ConfigureAwait( false );

            File.Copy( full, Path.Combine( overlay.Output, PathNames.FullPng ), overwrite: true );
            using var captured = Png.Load( full );
            Png.SaveDifference( baseline, captured, Path.Combine( overlay.Output, PathNames.FullDifferencePng ) );
            Proof.Require( Png.DifferenceBounds( baseline, captured ) is null, "Capture contains pixels absent from the plain grim desktop baseline" );
        }

        /// <summary>
        /// Ctrl+Shift+T makes the scene transparent, and Ctrl+Shift+S freezes the desktop under the overlay, which stays mapped. A drag over the
        /// frozen frame picks the region: the file must equal that rectangle of the desktop exactly, 200x150 for a 200x150 drag.
        /// </summary>
        public async Task Region( )
        {
            await overlay
                .Chord( PropertyNames.T, "ctrl", "shift" )
                .ConfigureAwait( false );

            await overlay
                .Chord( PropertyNames.S, "ctrl", "shift" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                                ?.GetValue<bool>( ) ==
                                            true &&
                                            snapshot
                                                .Nodes( PropertyNames.RegionPicker )
                                                .Any( ), "The region picker over a verified freeze", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( ProtocolNames.RegionPickerPng )
                .ConfigureAwait( false );

            await overlay
                .Point( "move 400 300\ndown\nmove 500 375\nmove 600 450\nup\nwarp 2 700", cancellation )
                .ConfigureAwait( false );

            var region = await Saved( ProtocolNames.Capture1Png )
                .ConfigureAwait( false );

            File.Copy( region, Path.Combine( overlay.Output, PathNames.RegionPng ), overwrite: true );
            using var crop = Png.Load( region );
            Proof.Require( crop is { Width: 200, Height: 150 }, $"The region capture is {crop.Width}x{crop.Height}, not 200x150" );
            using var expected = Png.Crop( baseline, new SKRectI( 400, 300, 600, 450 ) );
            Png.SaveDifference( expected, crop, Path.Combine( overlay.Output, PathNames.RegionDifferencePng ) );
            Proof.Require( Png.DifferenceBounds( crop, expected ) is null, "The region capture must equal the same rectangle of the desktop" );
            await app
                .SnapshotUntil( snapshot => snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is null &&
                                            !snapshot
                                                .Nodes( PropertyNames.RegionPicker )
                                                .Any( ), "The picker's own freeze must end with it", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        /// <summary>The colour picker's eyedropper picks what is shown: on this whiteboard the board, not the desktop it hides.</summary>
        public async Task Eyedropper( )
        {
            await OwnedOverlay
                .WaitAsync( overlay.Mapped, app.Process, "The restored overlay", cancellation: cancellation )
                .ConfigureAwait( false );

            await Click( PropertyNames.ToolbarPicker )
                .ConfigureAwait( false );

            await Until( nodes => nodes.Any( node => Key( node ) == TokenNames.Picker ), "The picker" )
                .ConfigureAwait( false );

            await Click( PropertyNames.PickerSample )
                .ConfigureAwait( false );

            using var shown = Png.Load( await overlay
                .Screenshot( ProtocolNames.PickerSamplingPng )
                .ConfigureAwait( false ) );

            await overlay
                .Point( "move 400 300\ndown\nup\nwarp 2 700", cancellation )
                .ConfigureAwait( false );

            var sampled = Png.Hex( Png.Pixel( shown, 400, 300 ) );
            await Until( nodes => nodes.Any( node => Key( node ) == ProtocolNames.PickerHex && Label( node ) == sampled ), "The sampled colour " + sampled )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( ProtocolNames.PickerSampledDesktopPng )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );
        }

        /// <summary>
        /// Ctrl+C copies a screenshot to the clipboard only and exits once it is published. While wl-copy is held, the overlay must be
        /// restored with a visible delivery chip, keep it through the palette, and still draw; releasing it publishes a real PNG.
        /// </summary>
        public async Task HeldClipboardDelivery( )
        {
            await overlay
                .Chord( PropertyNames.C, "ctrl" )
                .ConfigureAwait( false );

            await OwnedOverlay
                .Wait( ( ) => File.Exists( overlay.Private( "TMPDIR", ProtocolNames.CopyEntered ) ), app.Process, "The held wl-copy",
                    cancellation: cancellation )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( overlay.Mapped, app.Process, "The overlay during delivery", cancellation: cancellation )
                .ConfigureAwait( false );

            var held = await Nodes( )
                .ConfigureAwait( false );

            Proof.Require( held.Any( node => Key( node ) == ProtocolNames.ToolbarGrip ), "The toolbar must be back while delivery is held" );
            Proof.Require( held.Any( node => Label( node ) == Delivering ), "The delivery chip must say: " + Delivering );
            await overlay
                .Chord( PropertyNames.K, "ctrl" )
                .ConfigureAwait( false );

            await Until( nodes => nodes.Any( node => Key( node ) == ProtocolNames.PalettePanel ), "The palette" )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( ProtocolNames.PaletteDuringDeliveryPng )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            var escaped = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( !escaped
                .Nodes( PropertyNames.PalettePanel )
                .Any( ), "Escape must close the palette" );

            Proof.Require( escaped
                .Ui.OfType<JsonObject>( )
                .Any( node => Label( node ) == Delivering ), "Escape in the palette must keep the delivery" );

            await RequireDrawing( escaped )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( ProtocolNames.RestoredWithBlockedDeliveryPng )
                .ConfigureAwait( false );

            Proof.Require( !app.Process.HasExited, "Capture exited before the delivery sink was released" );

            await File
                .WriteAllTextAsync( overlay.Private( "TMPDIR", ProtocolNames.CopyRelease ), "", cancellation )
                .ConfigureAwait( false );

            var code = await app
                .Exit( 10 )
                .ConfigureAwait( false );

            Proof.Require( code == 0, "Clipboard-only capture must exit 0 after publishing, not " + code );
            var clipboard = await overlay
                .ClipboardRead( FormatNames.ImagePng )
                .ConfigureAwait( false );

            Proof.Require( clipboard is not null, "The clipboard must offer the screenshot as image/png" );
            var copy = Path.Combine( overlay.Output, PathNames.ClipboardPng );
            await File
                .WriteAllBytesAsync( copy, clipboard!, cancellation )
                .ConfigureAwait( false );

            using var published = Png.Load( copy );
            Proof.Require( published is { Width: 1280, Height: 720 }, $"The clipboard PNG is {published.Width}x{published.Height}, not 1280x720" );
        }

        /// <summary>F chooses the pen (P was the pen key when this proof was written); a stroke must commit while delivery is held.</summary>
        private async Task RequireDrawing( AppSnapshot before )
        {
            var count = Shapes( before );
            await overlay
                .Press( PropertyNames.F )
                .ConfigureAwait( false );

            await overlay
                .Point( "move 300 500\ndown\nmove 600 540\nup\nwarp 2 700", cancellation )
                .ConfigureAwait( false );

            var after = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( Shapes( after ) == count + 1, $"A stroke must commit while delivery is held: {count} shapes became {Shapes( after )}" );
            Proof.Require( after
                .Ui.OfType<JsonObject>( )
                .Any( node => Label( node ) == Delivering ), "Drawing must keep the delivery chip" );
        }

        private static int Shapes( AppSnapshot snapshot ) => snapshot.ActiveScene[ToolingTokens.PropertyNames.Shapes]!.AsArray( ).Count;
    }
}
