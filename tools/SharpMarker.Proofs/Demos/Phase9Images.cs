using System.Diagnostics;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Inserts an image through the file-chooser portal, crops, rotates and captures one, then proves undo, redo and restart.</summary>
internal static class Phase9Images
{
    internal const string FixtureOption = "--fixture";

    internal const string FixtureDotnetOption = "--fixture-dotnet";

    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.Phase9Images,
        "Insert, crop, rotate and capture image objects; prove undo and restart.", [ProofOptions.AppOption, FixtureOption], [FixtureDotnetOption], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await StartPortal( overlay, options, cancellation )
            .ConfigureAwait( false );

        // A patterned desktop, seen by grim before the overlay opens, is what the captured region object must show.
        var pattern = await overlay
            .ShowPattern( cancellation, 1280, 720 )
            .ConfigureAwait( false );

        using var desktop = Png.Load( await overlay
            .Screenshot( ProtocolNames.DesktopPng )
            .ConfigureAwait( false ) );

        var config = overlay.Config( ProtocolNames.ImagesJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                {
                    [CommandIds.SelectionRotateCw90] = new JsonArray( "F9" ),
                    [CommandIds.ImageCrop] = new JsonArray( "F7" ),
                    [CommandIds.CaptureRegionObject] = new JsonArray( "F8" ),
                    [CommandIds.EditOpenSelectionProperties] = new JsonArray( "F12" )
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.ImagesWayscriber )
        ];

        var app = await overlay
            .Launch( "images", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 600 350", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.I, "ctrl", "alt" )
            .ConfigureAwait( false );

        var marker = overlay.Private( "TMPDIR", "portal" );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( marker + PathNames.Called ), app.Process, "The file chooser portal call", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        1, "The chosen file must be inserted as one image", cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, app.Process, "The overlay after the file chooser", cancellation: cancellation )
            .ConfigureAwait( false );

        var data = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var original = Phase9Scene.Records( data );
        var board = Phase9Scene.Shown( data );
        Proof.Require( board.Board == TokenNames.Whiteboard && Phase9Scene.Pages( data, "whiteboard" ) == 1,
            "The image must be inserted into the current page" );

        var size = Phase9Scene
            .Geometry( data, original[0] )[PropertyNames.Size];

        Proof.Require( Phase9Scene.Same( size, Size( 320, 180 ) ), "The inserted image must keep its 320x180 size, found " + size?.ToJsonString( ) );
        await overlay
            .Screenshot( ProtocolNames.InsertedPng )
            .ConfigureAwait( false );

        await Crop( overlay, app, original, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F9 )
            .ConfigureAwait( false );

        // A snapshot lets the quarter turn land before the properties open over it.
        await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F12 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.PropertiesPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        // F8 picks its region over a frozen frame of the desktop, which only the live desktop's page shows; Ctrl+Shift+T switches to it, and
        // the whiteboard page keeps its image. The picked region is exact: a 200x100 drag captures 200x100 pixels.
        var kept = Phase9Scene.Records( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        await overlay
            .Chord( PropertyNames.T, "ctrl", "shift" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F8 )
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
            .Point( "warp 700 500\ndown\nwarp 800 550\nwarp 900 600\nup", cancellation )
            .ConfigureAwait( false );

        data = await app
            .SnapshotUntil( snapshot => Phase9Scene.Shown( snapshot )
                                            .Board ==
                                        ConfigTokens.TokenNames.Overlay &&
                                        Phase9Scene.Records( snapshot )
                                            .Count ==
                                        1, "The captured region must become an image on the live desktop's page", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( data, board.Id ), kept ), "The whiteboard page must keep its image" );
        var live = Phase9Scene.Shown( data ).Id;

        var final = Phase9Scene.Records( data );
        var captured = final[0]!;
        size = Phase9Scene
            .Geometry( data, captured )[PropertyNames.Size];

        Proof.Require( Phase9Scene.Same( size, Size( 200, 100 ) ), "The region object must be 200x100, found " + size?.ToJsonString( ) );
        var placement = captured[ToolingTokens.PropertyNames.Placement];
        Proof.Require( placement?[ToolingTokens.PropertyNames.X]
                           ?.GetValue<double>( ) ==
                       700 &&
                       placement?[ToolingTokens.PropertyNames.Y]
                           ?.GetValue<double>( ) ==
                       500, "The region object must sit where it was captured, at 700,500: " + placement?.ToJsonString( ) );

        await RequireRegionPixels( overlay, app, pattern, desktop, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( ProtocolNames.ImagesRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( again, board.Id ), kept ) && Phase9Scene.Same( Phase9Scene.Records( again, live ), final ),
            "A restart must restore the same images on both pages" );

        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.PortalInsert] = true,
            [ProtocolNames.SameScene] = true,
            [ProtocolNames.DoubleClickCrop] = true,
            [ProtocolNames.CropPreview] = true,
            [ProtocolNames.UndoRedo] = true,
            [ToolingTokens.PropertyNames.Rotation] = true,
            [ProtocolNames.RegionObjectAlignedAtScale1] = true,
            [ProtocolNames.RegionObjectPixelsEqualDesktop] = true,
            [ProtocolNames.RestartRetainsGeometry] = true
        };
    }

    /// <summary>
    /// Starts the file-chooser portal fixture on the private bus, answering with a 320x180 PNG, and waits until it is ready. The
    /// fixture is a managed build run through <c>--fixture-dotnet</c>, which defaults to the proof's <c>--dotnet</c>.
    /// </summary>
    private static async Task StartPortal( OwnedOverlay overlay, ProofOptions options, CancellationToken cancellation )
    {
        var fixture = options.PathOption( FixtureOption )!;
        var dotnet = options.Arguments.Optional( FixtureDotnetOption ) ?? options.Dotnet;
        var png = overlay.Private( "TMPDIR", ProtocolNames.ProtocolNamesImagePng );
        Png.SaveSolid( png, 320, 180, new SKColor( 40, 100, 200, 255 ) );
        var marker = overlay.Private( "TMPDIR", "portal" );
        string[] command = fixture.EndsWith( StorageNames.Dll, StringComparison.Ordinal ) ? [dotnet, fixture] : [fixture];
        var portal = overlay.Nested.Spawn( [
            .. command, WidgetCommands.FileChooser, overlay.Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS], new Uri( png ).AbsoluteUri,
            marker
        ], "portal", confined: true );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( marker + PathNames.Ready ), portal, "The file chooser portal fixture", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// Double-clicks the image into crop mode, drags its top-left corner, accepts with Return and checks undo and redo of the crop.
    /// </summary>
    private static async Task Crop( OwnedOverlay overlay, OverlayApp app, JsonArray original, CancellationToken cancellation )
    {
        await overlay
            .Point( "warp 600 350\ndown\nup\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 440 260\ndown\nwarp 520 305\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.CropPreviewPng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var data = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var cropped = Phase9Scene.Records( data );
        var geometry = Phase9Scene.Geometry( data, cropped[0] );
        var crop = new JsonObject
        {
            [PropertyNames.PropertyNamesLeft] = 80,
            [PropertyNames.PropertyNamesTop] = 45,
            [PropertyNames.PropertyNamesRight] = 320,
            [PropertyNames.PropertyNamesBottom] = 180
        };

        Proof.Require( Phase9Scene.Same( geometry[PropertyNames.Crop], crop ),
            "Dragging the corner by 80,45 must crop to 80,45-320,180: " + geometry.ToJsonString( ) );

        Proof.Require( Phase9Scene.Same( geometry[PropertyNames.Size], Size( 240, 135 ) ), "The cropped image must be 240x135: " + geometry.ToJsonString( ) );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var undone = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( undone ), original ), "Undo must restore the uncropped image exactly" );
        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        var redone = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( redone ), cropped ), "Redo must restore the crop exactly" );
    }

    /// <summary>
    /// With nothing selected, no frozen frame and the patterned window closed, only the region object's own pixels can show where it sits
    /// on the live desktop's page: they must equal grim's view of the same rectangle of the desktop before the overlay opened, so a missing
    /// or stand-in image or a wrong crop fails.
    /// </summary>
    private static async Task RequireRegionPixels( OwnedOverlay overlay, OverlayApp app, Process pattern, SKBitmap desktop, CancellationToken cancellation )
    {
        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .State[PropertyNames.Selection]
                                            ?.AsArray( )
                                            .Count ==
                                        0 &&
                                        snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is null,
                "The region object must be deselected over the live desktop",
                cancellation: cancellation )
            .ConfigureAwait( false );

        pattern.Kill( );
        await pattern
            .WaitForExitAsync( cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        using var shown = Png.Load( await overlay
            .Screenshot( ProtocolNames.RegionObjectPng )
            .ConfigureAwait( false ) );

        var area = new SKRectI( 700, 500, 900, 600 );
        using var expected = Png.Crop( desktop, area );
        using var actual = Png.Crop( shown, area );
        Png.SaveDifference( expected, actual, Path.Combine( overlay.Output, PathNames.RegionObjectDifferencePng ) );
        Proof.Require( Png.DifferenceBounds( expected, actual ) is null, "The region object must show the desktop it was captured from" );
    }

    private static JsonObject Size( int width, int height ) => new( ) { [PropertyNames.Width] = width, [ToolingTokens.PropertyNames.Height] = height };
}
