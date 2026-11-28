using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Zooms a transparent overlay over a terminal, which freezes the desktop below, and exports the annotated result.</summary>
internal static class Phase7Zoom
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase7Zoom, "Zoom over a frozen desktop and export it annotated.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 360", cancellation )
            .ConfigureAwait( false );

        var terminal = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], "desktop", confined: true );
        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                                         .Query( "clients" )
                                         .ConfigureAwait( false ))?.AsArray( )
                                     .Count >
                                     0, terminal, "The terminal window", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "printf 'FROZEN DESKTOP\\n'" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var desktop = await overlay
            .Screenshot( ProtocolNames.DesktopPng )
            .ConfigureAwait( false );

        var captures = Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;

        var config = overlay.Config( LocalNames.ZoomJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = captures,
                    [PropertyNames.FilenameTemplate] = "zoom",
                    [ToolingTokens.PropertyNames.AllowPortalFallback] = false,
                    [ToolingTokens.PropertyNames.CopyToClipboard] = false
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session, Path.Combine( overlay.Nested.Root, LocalNames.ZoomWayscriber )
        ];

        var app = await overlay
            .Launch( "app", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 100, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Equal, "ctrl", "alt" )
            .ConfigureAwait( false );

        // Every snapshot keeps its viewport state as evidence.
        async Task<AppSnapshot> Snapshot( )
        {
            var snapshot = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            overlay.Keep( LocalNames.StateJson, snapshot.State );

            return snapshot;
        }

        await OwnedOverlay
            .WaitAsync( async ( ) => (await Snapshot( )
                                         .ConfigureAwait( false ))
                                     .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                     ?.GetValue<bool>( ) ==
                                     true, app.Process, "The verified frozen desktop", cancellation: cancellation )
            .ConfigureAwait( false );

        var reference = await Snapshot( )
            .ConfigureAwait( false );

        var zoom = reference.State[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( );
        Proof.Require( zoom > 1, "Ctrl+Alt+= must zoom in, but the zoom is " + zoom );
        File.Copy( reference.Image, Path.Combine( options.Output, LocalNames.ZoomReferencePng ), overwrite: true );
        await overlay
            .Screenshot( LocalNames.ZoomOverlayPng )
            .ConfigureAwait( false );

        // The annotated export must use the same verified desktop pixels, leaving out only the chrome.
        await overlay
            .Chord( PropertyNames.D, "ctrl", "alt" )
            .ConfigureAwait( false );

        var exported = Path.Combine( captures, LocalNames.ZoomPng );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( exported ), app.Process, "The annotated export", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( exported, Path.Combine( options.Output, LocalNames.AnnotatedPng ), overwrite: true );
        Compare( exported, reference.Image, desktop );
        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var reset = (await Snapshot( )
            .ConfigureAwait( false )).State[PropertyNames.Viewport]!;

        Proof.Require( reset[PropertyNames.Zoom]!.GetValue<double>( ) == 1 && reset[PropertyNames.Frozen] is null,
            "Escape must return to 1x and release the frozen desktop: " + reset.ToJsonString( ) );

        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.VerifiedFrozenDesktop] = true,
            [LocalNames.AnnotatedExportEqualsPaintedCanvas] = true,
            [LocalNames.ZoomChangesDesktopPixels] = true,
            [LocalNames.ResetReleasesBackground] = true
        };
    }

    /// <summary>The export equals the painted canvas between the toolbar and the status bar, and differs from the unzoomed desktop.</summary>
    private static void Compare( string exported, string painted, string desktop )
    {
        using var actual = Png.Load( exported );
        using var canvas = Png.Load( painted );
        using var plain = Png.Load( desktop );
        var band = new SKRectI( 0, 160, 1280, 600 );
        using var actualBand = Png.Crop( actual, band );
        using var canvasBand = Png.Crop( canvas, band );
        Proof.Require( Png.DifferenceBounds( actualBand, canvasBand ) is null, "The annotated export must equal the painted canvas outside the chrome" );
        Proof.Require( Png.DifferenceBounds( actual, plain ) is not null, "Zoom must transform desktop pixels" );
    }
}

file static class LocalNames
{
    internal const string AnnotatedExportEqualsPaintedCanvas = "annotated_export_equals_painted_canvas";

    internal const string AnnotatedPng = "annotated.png";

    internal const string Phase7Zoom = "phase7-zoom";

    internal const string ResetReleasesBackground = "reset_releases_background";

    internal const string StateJson = "state.json";

    internal const string VerifiedFrozenDesktop = "verified_frozen_desktop";

    internal const string ZoomChangesDesktopPixels = "zoom_changes_desktop_pixels";

    internal const string ZoomJson = "zoom.json";

    internal const string ZoomOverlayPng = "zoom-overlay.png";

    internal const string ZoomPng = "zoom.png";

    internal const string ZoomReferencePng = "zoom-reference.png";

    internal const string ZoomWayscriber = "zoom.wayscriber";
}
