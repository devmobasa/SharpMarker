using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class Phase9Redaction
{
    /// <summary>
    /// A launch in transparent mode opens the live desktop's board without freezing, and the restored whiteboard keeps its blur. A new
    /// blur freezes the desktop in memory only, with a Go live chip; undo returns to the live desktop,
    /// redo brings the blur back as a placeholder, and Ctrl+Shift+T goes live while keeping the blurs.
    /// </summary>
    private static async Task LiveStartAndFreeze( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await Task
            .Delay( 1000, cancellation )
            .ConfigureAwait( false );

        var startup = await app
            .Snapshot( LocalNames.StartupTransparentPng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( Board( startup ) == ConfigTokens.TokenNames.Overlay &&
                       !Frozen( startup ) &&
                       Phase9Scene.Records( startup )
                           .Count ==
                       0, "A transparent launch must open the empty live desktop without freezing: " + startup.ActiveScene.ToJsonString( ) );

        var whiteboard = startup.Document[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .OfType<JsonObject>( )
            .Single( page => page[PropertyNames.Board]
                                 ?.ToString( ) ==
                             TokenNames.Whiteboard );

        Proof.Require( whiteboard[ToolingTokens.PropertyNames.Shapes]!.AsArray( )
                           .Count ==
                       1, "The restored whiteboard must keep its blur: " + whiteboard.ToJsonString( ) );

        await overlay
            .Palette( "Blur" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 240 280\ndown\nwarp 420 400\nup", cancellation )
            .ConfigureAwait( false );

        var frozen = await app
            .SnapshotUntil( Frozen, "A blur over the desktop must freeze it", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( frozen
                           .ActiveScene[PropertyNames.Background]?[PropertyNames.Type]
                           ?.ToString( ) ==
                       LocalNames.Inherit, "The freeze must stay out of the scene: " + frozen.ActiveScene.ToJsonString( ) );

        Proof.Require( frozen.Document[PropertyNames.Assets]!.AsArray( )
                           .Count ==
                       0, "The frozen desktop must not enter the session's images" );

        Proof.Require( Mode( frozen, 0 ) == LocalNames.Blur, "The redaction must be a blur, found " + Mode( frozen, 0 ) );
        Proof.Require( frozen
            .Nodes( PropertyNames.ZoomPillLive )
            .Any( ), "A frozen desktop must offer Go live" );

        Proof.Require( !Placeholder( frozen, 330, 340 ), "A blur over frozen pixels must blur them, not show the placeholder" );
        await overlay
            .Screenshot( LocalNames.FrozenBlurPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var undone = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Frozen( undone ) &&
                       Phase9Scene.Records( undone )
                           .Count ==
                       0, "One undo must remove the blur and return to the live desktop" );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        var redone = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Frozen( redone ) &&
                       Phase9Scene.Records( redone )
                           .Count ==
                       1, "Redo must bring the blur back without freezing" );

        await overlay
            .Point( "warp 560 280\ndown\nwarp 700 400\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( Frozen, "A second blur must freeze the desktop again", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.T, "ctrl", "shift" )
            .ConfigureAwait( false );

        var live = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Frozen( live ) &&
                       Phase9Scene.Records( live )
                           .Count ==
                       2, "Ctrl+Shift+T must go live and keep both blurs" );

        Proof.Require( !live
            .Nodes( PropertyNames.ZoomPillLive )
            .Any( ), "The Go live chip must leave with the freeze" );

        await overlay
            .Screenshot( LocalNames.GoLivePng )
            .ConfigureAwait( false );
    }

    /// <summary>Pastes a checkerboard on the whiteboard and draws each redaction mode over it; returns the snapshot of the result.</summary>
    private static async Task<AppSnapshot> ModesOverImage( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Whiteboard" )
            .ConfigureAwait( false );

        var png = overlay.Private( "TMPDIR", ProtocolNames.PatternPng );
        Png.SaveChecker( png, 600, 280, 12, new SKColor( 20, 90, 240, 255 ), new SKColor( 230, 30, 50, 255 ) );
        await overlay
            .ClipboardOffer( FormatNames.ImagePng, await File
                .ReadAllBytesAsync( png, cancellation )
                .ConfigureAwait( false ), cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.V, "ctrl" )
            .ConfigureAwait( false );

        await Task
            .Delay( 500, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Redaction" )
            .ConfigureAwait( false );

        string[] labels = ["Secure", "Black out", "Blur", "Pixelate"];
        for ( var index = 0; index < labels.Length; index++ )
        {
            await overlay
                .Palette( labels[index] )
                .ConfigureAwait( false );

            var left = 170 + index * 140;
            await overlay
                .Point( $"warp {left} 310\ndown\nsleep 100\nwarp {left + 110} 410\nsleep 150\nup", cancellation )
                .ConfigureAwait( false );
        }

        var original = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var records = Phase9Scene.Records( original );
        Proof.Require( records.Count == 6,
            "The blur, the image and four redactions must be on the whiteboard's page: " + original.ActiveScene.ToJsonString( ) );

        var modes = records
            .Where( record => record?[PropertyNames.Type]
                                  ?.ToString( ) ==
                              LocalNames.Redaction )
            .Select( record => Phase9Scene.Geometry( original, record ) );

        var last = Phase9Scene
            .Texts( modes, "mode" )
            .TakeLast( 4 )
            .ToArray( );

        Proof.Require( last.SequenceEqual( Modes ), "The four redactions must be Secure, BlackOut, Blur and Pixelate: " + string.Join( ", ", last ) );
        await overlay
            .Screenshot( LocalNames.ModesOverImagePng )
            .ConfigureAwait( false );

        return original;
    }

    /// <summary>Saves a sanitized copy: a new session whose redactions are flattened into new assets, leaving the original as it was.</summary>
    private static async Task SanitizedCopy( OwnedOverlay overlay, OverlayApp app, AppSnapshot original, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Save sanitized copy" )
            .ConfigureAwait( false );

        await overlay
            .Type( "Shareable" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var destination = Path.Combine( overlay.Environment[ConfigTokens.EnvironmentNames.XDGDATAHOME], ConfigTokens.PathNames.Wayscriber,
            ConfigTokens.PathNames.Sessions, LocalNames.ShareableWayscriber );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( destination ), app.Process, "The sanitized copy", 15, cancellation )
            .ConfigureAwait( false );

        var flattened = JsonNode.Parse( await File
            .ReadAllTextAsync( destination, cancellation )
            .ConfigureAwait( false ) )!.AsObject( );

        Proof.Require( !Phase9Scene.Same( flattened[PropertyNames.Info]?[PropertyNames.Id], original
            .Session[PropertyNames.Info]?[PropertyNames.Id] ), "The sanitized copy must be a new session" );

        var document = flattened[ToolingTokens.PropertyNames.Document]!;
        Proof.Require( document[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .All( scene => scene?[ToolingTokens.PropertyNames.Shapes]
                               ?.AsArray( )
                               .Count ==
                           0 ), "Every scene of the sanitized copy must be flattened, with no shapes left" );

        Proof.Require( document[LocalNames.DeletedScenes]
                           ?.AsArray( )
                           .Count ==
                       0, "The sanitized copy must not keep deleted scenes" );

        var old = original.Document[PropertyNames.Assets]!
            .AsArray( )
            .Select( asset => asset?[PropertyNames.Id]
                ?.ToString( ) )
            .ToHashSet( );

        var assets = document[PropertyNames.Assets]!.AsArray( );
        Proof.Require( assets.Count > 0 &&
                       assets.All( asset => !old.Contains( asset?[PropertyNames.Id]
                           ?.ToString( ) ) ), "The sanitized copy must hold only new flattened assets" );

        var after = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( after ), Phase9Scene.Records( original ) ), "Sanitizing adopted or changed the source" );
        await overlay
            .Screenshot( LocalNames.SanitizedNoticePng )
            .ConfigureAwait( false );
    }

    private static string? Board( AppSnapshot snapshot ) => snapshot
        .ActiveScene[PropertyNames.Board]
        ?.ToString( );

    private static bool Frozen( AppSnapshot snapshot ) => snapshot
        .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is JsonObject;

    /// <summary>Whether the snapshot's frame shows the waiting blur's Secure-coloured placeholder at this logical point.</summary>
    private static bool Placeholder( AppSnapshot snapshot, int x, int y )
    {
        using var frame = Png.Load( snapshot.Image );
        var scale = frame.Width / 1280f;

        return frame.GetPixel( ( int ) (x * scale), ( int ) (y * scale) ) == new SKColor( 28, 31, 38 );
    }

    private static string? Mode( AppSnapshot snapshot, int index ) => Phase9Scene
        .Geometry( snapshot, Phase9Scene
            .Records( snapshot )[index] )[ToolingTokens.PropertyNames.Mode]
        ?.ToString( );
}

file static class LocalNames
{
    internal const string Blur = "Blur";

    internal const string DeletedScenes = "deletedScenes";

    internal const string FrozenBlurPng = "frozen-blur.png";

    internal const string GoLivePng = "go-live.png";

    internal const string Inherit = "inherit";

    internal const string ModesOverImagePng = "modes-over-image.png";

    internal const string Redaction = "redaction";

    internal const string SanitizedNoticePng = "sanitized-notice.png";

    internal const string ShareableWayscriber = "Shareable.wayscriber";

    internal const string StartupTransparentPng = "startup-transparent.png";
}
