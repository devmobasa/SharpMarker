using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Copies a locked callout and an image object from a daemon into a separate active instance with its own state, through the real
/// private clipboard, then proves new ids, visible pixels, undo, another scene, a selection PNG, schema refusal and restart.
/// </summary>
internal static class Phase9Clipboard
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.Phase9Clipboard,
        "Copy objects with their images between isolated daemon and active instances.", [ProofOptions.AppOption], [], [], Run );

    private const string ShapesMime = "application/x-wayscriber-shapes";

    private static readonly SKColor Blue = new( 40, 100, 200, 255 );

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 600 320", cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.ClipboardJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                {
                    [CommandIds.ToolCallout] = new JsonArray( "F2" ),
                    [CommandIds.ToolSelect] = new JsonArray( "F3" ),
                    [CommandIds.SceneNew] = new JsonArray( "Ctrl+F1" ),
                    [CommandIds.EditCopyAsImage] = new JsonArray( "Ctrl+F2" ),
                    [CommandIds.EditLockSelection] = new JsonArray( "Ctrl+F3" )
                }
            } );

        var source = await Launch( overlay, config, "daemon", "daemon", daemon: true, cancellation: cancellation )
            .ConfigureAwait( false );

        var payload = await CopyLocked( overlay, source, cancellation )
            .ConfigureAwait( false );

        var sourceIds = payload[ToolingTokens.PropertyNames.Shapes]!
            .AsArray( )
            .Select( shape => shape?[PropertyNames.Id]
                ?.ToString( ) )
            .ToHashSet( );

        // SIGUSR1 hides the daemon's overlay; the active instance has its own state folder and session.
        source.Signal( HarnessSignal.Activate );
        await OwnedOverlay
            .WaitAsync( async ( ) => !await overlay
                .Mapped( )
                .ConfigureAwait( false ), source.Process, "The hidden daemon overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        var target = await Launch( overlay, config, "active", "active", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 500 350", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.V, "ctrl" )
            .ConfigureAwait( false );

        var transferred = await target
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        2, "The active instance must paste both objects", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( transferred.Document[PropertyNames.Assets]!.AsArray( )
                           .Count ==
                       1, "The paste must bring the image's asset with it" );

        Proof.Require( !Phase9Scene
            .Records( transferred )
            .Any( shape => sourceIds.Contains( shape?[PropertyNames.Id]
                ?.ToString( ) ) ), "Pasted objects must get new ids" );

        Proof.Require( Phase9Scene
            .Records( transferred )
            .All( shape => shape?[PropertyNames.Locked]
                               ?.GetValue<bool>( ) ==
                           false ), "Pasted objects must be unlocked" );

        await ImageVisible( overlay, target, transferred, ProtocolNames.TransferredPng, cancellation )
            .ConfigureAwait( false );

        var before = await AnotherScene( overlay, target, payload, cancellation )
            .ConfigureAwait( false );

        target.Signal( HarnessSignal.Terminate );
        source.Signal( HarnessSignal.Terminate );
        Proof.Require( await target
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0 &&
                       await source
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0, "Both instances must exit cleanly after SIGTERM" );

        var restoredApp = await Launch( overlay, config, ProtocolNames.ActiveRestored, "active", restore: true, cancellation: cancellation )
            .ConfigureAwait( false );

        var restored = await restoredApp
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( restored ), before ), "A restart must restore the pasted objects" );
        await ImageVisible( overlay, restoredApp, restored, ProtocolNames.RestoredPng, cancellation )
            .ConfigureAwait( false );

        await restoredApp
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.DaemonToActive] = true,
            [ProtocolNames.AnotherSceneAndSession] = true,
            [ProtocolNames.EmbeddedImageTransferred] = true,
            [ProtocolNames.TransferredPixelsVisible] = true,
            [ProtocolNames.LockedCopyUnlockedPaste] = true,
            [ProtocolNames.NewIds] = true,
            [ProtocolNames.OneStepUndoRedo] = true,
            [ProtocolNames.SelectionPng] = true,
            [ProtocolNames.WrongSchemaRefused] = true,
            [ProtocolNames.RestoredObjectPixels] = true
        };
    }

    /// <summary>
    /// Starts an instance with a state folder of its own. A daemon starts hidden and SIGUSR1 shows its overlay. A restored instance
    /// reuses the state folder an earlier one left.
    /// </summary>
    private static async Task<OverlayApp> Launch( OwnedOverlay overlay, string config, string name, string state, bool daemon = false, bool restore = false,
        CancellationToken cancellation = default )
    {
        var folder = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, state + CliOptions.State );
        Proof.Require( restore || !Directory.Exists( folder ), "A new instance needs a new state folder: " + folder );
        Directory.CreateDirectory( folder );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        string[] arguments =
        [
            daemon ? CliOptions.Daemon : CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            Path.Combine( folder, PathNames.DocumentWayscriber )
        ];

        var environment = new Dictionary<string, string> { [ConfigTokens.EnvironmentNames.XDGSTATEHOME] = folder };
        var app = await overlay
            .Launch( name, arguments, environment, mapped: !daemon, cancellation: cancellation )
            .ConfigureAwait( false );

        if ( daemon )
        {
            await Task
                .Delay( 500, cancellation )
                .ConfigureAwait( false );

            app.Signal( HarnessSignal.Activate );
            await OwnedOverlay
                .WaitAsync( overlay.Mapped, app.Process, name, cancellation: cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );
        }

        return app;
    }

    /// <summary>
    /// Pastes a blue PNG into the daemon, adds a callout, locks both and copies them. Returns the object payload read back from the
    /// clipboard: both shapes, locked, with the image's asset embedded.
    /// </summary>
    private static async Task<JsonObject> CopyLocked( OwnedOverlay overlay, OverlayApp source, CancellationToken cancellation )
    {
        var png = Path.Combine( overlay.Nested.Root, PathNames.PastedPng );
        Png.SaveSolid( png, 320, 180, Blue );
        await overlay
            .ClipboardOffer( FormatNames.ImagePng, await File
                .ReadAllBytesAsync( png, cancellation )
                .ConfigureAwait( false ), cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.V, "ctrl" )
            .ConfigureAwait( false );

        await source
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        1, "The daemon must paste the PNG as an image", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F2 )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 800 320\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await source
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        2, "The daemon must add a callout", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F3, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.C, "ctrl" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                .ClipboardTypes( )
                .ConfigureAwait( false )).Contains( ShapesMime ), source.Process, "The copied objects on the clipboard", cancellation: cancellation )
            .ConfigureAwait( false );

        var payload = JsonNode.Parse( await overlay
                                          .ClipboardRead( ShapesMime )
                                          .ConfigureAwait( false ) ??
                                      throw new ProofFailure( "The clipboard offers no " + ShapesMime ) )!.AsObject( );

        Proof.Require( payload[ToolingTokens.PropertyNames.Shapes]
                           ?.AsArray( )
                           .Count ==
                       2 &&
                       payload[PropertyNames.Assets]
                           ?.AsArray( )
                           .Count ==
                       1, "The copy must hold both objects and the image's asset" );

        Proof.Require( payload[ToolingTokens.PropertyNames.Shapes]!
            .AsArray( )
            .All( shape => shape?[PropertyNames.Locked]
                               ?.GetValue<bool>( ) ==
                           true ), "The copied objects must be locked" );

        return payload;
    }

    /// <summary>Waits until a screenshot shows the image object's own blue at its centre.</summary>
    private static async Task ImageVisible( OwnedOverlay overlay, OverlayApp app, AppSnapshot snapshot, string picture, CancellationToken cancellation )
    {
        var image = Phase9Scene
            .Records( snapshot )
            .First( shape => shape?[PropertyNames.Type]
                                 ?.ToString( ) ==
                             TokenNames.Image )!;

        var size = Phase9Scene
            .Geometry( snapshot, image )[PropertyNames.Size]!;

        var x = ( int ) Math.Round( image[ToolingTokens.PropertyNames.Placement]![ToolingTokens.PropertyNames.X]!.GetValue<double>( ) +
                                    size[PropertyNames.Width]!.GetValue<double>( ) / 2 );

        var y = ( int ) Math.Round( image[ToolingTokens.PropertyNames.Placement]![ToolingTokens.PropertyNames.Y]!.GetValue<double>( ) +
                                    size[ToolingTokens.PropertyNames.Height]!.GetValue<double>( ) / 2 );

        await OwnedOverlay
            .WaitAsync( async ( ) =>
                {
                    using var shot = Png.Load( await overlay
                        .Screenshot( picture )
                        .ConfigureAwait( false ) );

                    var pixel = Png.Pixel( shot, x, y );

                    return (pixel.R, pixel.G, pixel.B) == (Blue.Red, Blue.Green, Blue.Blue);
                }, app.Process, $"The image's blue at {x},{y} in {picture}", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// Undoes and redoes the paste as one step, pastes again into a new scene, copies the selection as a PNG and refuses a payload
    /// with the wrong schema version. Returns the records the scene holds at the end.
    /// </summary>
    private static async Task<JsonArray> AnotherScene( OwnedOverlay overlay, OverlayApp target, JsonObject payload, CancellationToken cancellation )
    {
        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await target
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        0, "One undo must remove the whole paste", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await target
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        2, "One redo must restore the whole paste", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F1, "ctrl" )
            .ConfigureAwait( false );

        await target
            .SnapshotUntil( snapshot => Phase9Scene.Pages( snapshot, "whiteboard" ) == 2 &&
                                        Phase9Scene.Records( snapshot )
                                            .Count ==
                                        0, "Ctrl+F1 must add a second, empty whiteboard page", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.V, "ctrl" )
            .ConfigureAwait( false );

        await target
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        2, "The objects must paste into the new scene", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F2, "ctrl" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                .ClipboardTypes( )
                .ConfigureAwait( false )).Contains( ProtocolNames.ImagePng ), target.Process, "The selection PNG on the clipboard", cancellation: cancellation )
            .ConfigureAwait( false );

        var selection = await overlay
                            .ClipboardRead( FormatNames.ImagePng )
                            .ConfigureAwait( false ) ??
                        throw new ProofFailure( "The clipboard offers no image/png" );

        Proof.Require( selection
            .AsSpan( )
            .StartsWith( PngSignature ), "Copy as image must put a PNG on the clipboard" );

        await File
            .WriteAllBytesAsync( Path.Combine( overlay.Output, PathNames.SelectionPng ), selection, cancellation )
            .ConfigureAwait( false );

        var invalid = payload
            .DeepClone( )
            .AsObject( );

        invalid[ToolingTokens.PropertyNames.SchemaVersion] = 2;
        await overlay
            .ClipboardOffer( ShapesMime, Encoding.UTF8.GetBytes( invalid.ToJsonString( ) ), cancellation: cancellation )
            .ConfigureAwait( false );

        var before = Phase9Scene.Records( await target
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        await overlay
            .Chord( PropertyNames.V, "ctrl" )
            .ConfigureAwait( false );

        await Task
            .Delay( 600, cancellation )
            .ConfigureAwait( false );

        var after = Phase9Scene.Records( await target
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        Proof.Require( Phase9Scene.Same( after, before ), "A payload with schema version 2 must be refused" );

        return before;
    }
}
