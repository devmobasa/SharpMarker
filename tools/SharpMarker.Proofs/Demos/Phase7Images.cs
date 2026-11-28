using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Imports a PNG through a private-bus fake file-chooser portal, pastes the same PNG from the real Wayland clipboard, then saves and
/// restores both image scenes.
/// </summary>
internal static class Phase7Images
{
    private const string FixtureOption = "--fixture";

    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase7Images, "Import and paste PNG scenes, then save and restore them.",
        [ProofOptions.AppOption, FixtureOption], [], [], Run );

    private static readonly SKColor Blue = new( 40, 100, 200 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 2 700", cancellation )
            .ConfigureAwait( false );

        var png = overlay.Private( "TMPDIR", LocalNames.ImportPng );
        Png.SaveSolid( png, 320, 180, Blue );

        // The TestSupport fixture answers the file chooser on the private bus with this PNG.
        var marker = overlay.Private( "TMPDIR", "portal" );
        var portal = overlay.Nested.Spawn( [
            .. options.Command( options.PathOption( FixtureOption )! ), WidgetCommands.FileChooser,
            overlay.Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS], new Uri( png ).AbsoluteUri, marker
        ], "portal", confined: true );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( marker + PathNames.Ready ), portal, "The file-chooser fixture", 20, cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.ImagesJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 1 }
            } );

        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.ImagesWayscriber );
        string[] arguments = [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session, session];
        await overlay
            .ClipboardOffer( FormatNames.ImagePng, await File
                .ReadAllBytesAsync( png, cancellation )
                .ConfigureAwait( false ), name: "clipboard", cancellation: cancellation )
            .ConfigureAwait( false );

        var app = await overlay
            .Launch( "app", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 100, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.O, "ctrl" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( marker + PathNames.Called ), app.Process, "The portal request", cancellation: cancellation )
            .ConfigureAwait( false );

        await Scenes( app, 2, "The imported scene", cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, app.Process, "The overlay after import", cancellation: cancellation )
            .ConfigureAwait( false );

        var first = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Centre( first.Image ), "The imported scene must paint the PNG's pixels" );
        await Shown( overlay, app, LocalNames.ImportedPng, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.V, "ctrl", "shift" )
            .ConfigureAwait( false );

        await Scenes( app, 3, "The pasted scene", cancellation )
            .ConfigureAwait( false );

        var pasted = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( pasted.Document[PropertyNames.Assets]!.AsArray( )
                           .Count ==
                       1, "Identical images must share their asset" );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        Proof.Require( File.Exists( session ), "Shutdown must save the session" );
        File.Copy( session, Path.Combine( options.Output, LocalNames.SavedWayscriber ), overwrite: true );

        var restored = await overlay
            .Launch( "restored", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 100, cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( again.Document[ToolingTokens.PropertyNames.Scenes]!.AsArray( )
                           .Count ==
                       3, "A restart must restore all three scenes" );

        Proof.Require( Centre( again.Image ), "The restored scene must paint the PNG's pixels" );
        await Shown( overlay, restored, ProtocolNames.RestoredPng, cancellation )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.PortalImport] = true,
            [LocalNames.ClipboardPaste] = true,
            [LocalNames.AssetDeduplicated] = true,
            [LocalNames.RestartRestoresPixels] = true
        };
    }

    private static Task Scenes( OverlayApp app, int count, string what, CancellationToken cancellation ) => OwnedOverlay.WaitAsync( async ( ) => (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Document[ToolingTokens.PropertyNames.Scenes]!.AsArray( )
        .Count ==
        count, app.Process, what, cancellation: cancellation );

    /// <summary>Waits until grim shows the PNG's colour at the centre of the output.</summary>
    private static Task Shown( OwnedOverlay overlay, OverlayApp app, string name, CancellationToken cancellation ) => OwnedOverlay.WaitAsync( async ( ) =>
        Centre( await overlay
            .Screenshot( name )
            .ConfigureAwait( false ) ), app.Process, "The compositor showing " + name, cancellation: cancellation );

    private static bool Centre( string image )
    {
        using var bitmap = Png.Load( image );

        return Png.Pixel( bitmap, 640, 360 ) is { R: 40, G: 100, B: 200 };
    }
}

file static class LocalNames
{
    internal const string AssetDeduplicated = "asset_deduplicated";

    internal const string ClipboardPaste = "clipboard_paste";

    internal const string ImportedPng = "imported.png";

    internal const string ImportPng = "import.png";

    internal const string Phase7Images = "phase7-images";

    internal const string PortalImport = "portal_import";

    internal const string RestartRestoresPixels = "restart_restores_pixels";

    internal const string SavedWayscriber = "saved.wayscriber";
}
