using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>
/// Full-frame proofs that the live overlay equals an independent offscreen render of the same view, compared over every RGBA
/// channel with no masked region: after a drawn stroke at scales 1, 2 and 1.25, and after real zoom and pan input has settled.
/// </summary>
internal static class PixelProofs
{
    private static readonly (string Name, string Xml)[] Protocols =
    [
        ("layer", ProtocolNames.WlrLayerShellUnstableV1Xml),
        ("fractional", ProtocolNames.FractionalScaleV1Xml), ("viewport", ProtocolNames.ViewporterXml), ("xdg", ProtocolNames.XdgShellXml)
    ];

    internal static string Folder( double scale ) => ProtocolNames.PixelsScale + OverlayValidation.Text( scale );

    /// <summary>Draws a stroke with the real pointer and compares the whole live frame with the application's reference render.</summary>
    public static async Task Pixels( ProofOptions options, string diagnostics, double scale, CancellationToken cancellation )
    {
        var fractional = scale == 1.25;
        var (width, height) = fractional ? (642, 360) : (640, 360);
        var units = ( long ) Math.Round( scale * 120 );
        var pixelWidth = ( int ) FractionalScale.Dimension( width, units );
        var pixelHeight = ( int ) FractionalScale.Dimension( height, units );
        await using var overlay = await OwnedOverlay
            .Start( options, Folder( scale ), pixelWidth, pixelHeight, scale, fractional,
                cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.PixelsJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.Visible] = false }
            } );

        var environment = new Dictionary<string, string>
        {
            [EnvironmentNames.WAYSCRIBERDIAGNOSTICSCALE] = OverlayValidation.Text( scale ),
            [EnvironmentNames.WAYSCRIBERFRACTIONALSCALE] = fractional ? "1" : "0"
        };

        var app = await overlay
            .Launch( "application", [
                CliOptions.Active, CliOptions.Mode, "whiteboard", CliOptions.Config, config, CliOptions.Session,
                overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.PixelsWayscriber )
            ], environment, application: diagnostics, cancellation: cancellation )
            .ConfigureAwait( false );

        var points = new[] { 60, 130, 430, 190, 2, 350 }
            .Select( value => ( int ) Math.Round( value * scale ) )
            .ToArray( );

        await overlay
            .Gesture( $"drag {points[0]} {points[1]} {points[2]} {points[3]} 25\nwarp {points[4]} {points[5]}", cancellation: cancellation )
            .ConfigureAwait( false );

        // Entered text and toolbar interactions are covered by the application demo.
        var reference = await app
            .Reference( ProtocolNames.PixelsPng, cancellation )
            .ConfigureAwait( false );

        var offscreen = Path.Combine( overlay.Output, PathNames.OffscreenPng );
        File.Copy( reference.Image, offscreen, overwrite: true );
        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        using var live = Png.Load( await overlay
            .Screenshot( ProtocolNames.LivePng )
            .ConfigureAwait( false ) );

        var expected = Png.Load( offscreen );
        try
        {
            Proof.Require( (live.Width, live.Height) == (pixelWidth, pixelHeight) && (expected.Width, expected.Height) == (pixelWidth, pixelHeight),
                $"Live {live.Width}x{live.Height} and offscreen {expected.Width}x{expected.Height} must both be {pixelWidth}x{pixelHeight}" );

            var kind = "raw independent render";
            if ( fractional )
            {
                await app
                    .Stop( HarnessSignal.Terminate, 5 )
                    .ConfigureAwait( false );

                var presented = await PresentReference( overlay, expected, cancellation )
                    .ConfigureAwait( false );

                expected.Dispose( );
                expected = presented;
                kind = "independent render presented through identical half-rounded viewport";
            }

            Compare( overlay.Output, live, expected,
                new JsonObject
                {
                    [ToolingTokens.PropertyNames.Scale] = scale,
                    [ProtocolNames.DifferentPixelsBounds] = null,
                    [PropertyNames.Context] = "owned headless compositor",
                    [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
                    [ProtocolNames.ComparedChannels] = "RGBA",
                    [ProtocolNames.PixelSize] = new JsonArray( pixelWidth, pixelHeight ),
                    [ProtocolNames.ReferenceKind] = kind,
                    [ProtocolNames.ExcludedCompositorRegionsLogical] = new JsonArray( )
                }, "Live/offscreen pixels differ at" );
        }
        finally
        {
            expected.Dispose( );
        }

        if ( !app.Process.HasExited )
        {
            await app
                .Stop( HarnessSignal.Terminate, 5 )
                .ConfigureAwait( false );
        }
    }

    /// <summary>Zooms with the real shortcut, pans with the middle button and compares the settled frame with a sharp render.</summary>
    public static async Task ZoomPan( ProofOptions options, string diagnostics, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, ProtocolNames.ZoomPan, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.ViewJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "application", [
                CliOptions.Active, CliOptions.Mode, "whiteboard", CliOptions.Config, config, CliOptions.Session,
                overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.ViewWayscriber )
            ], application: diagnostics, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "path 200,250 250,210 300,270 350,240\nwarp 640 400", cancellation: cancellation )
            .ConfigureAwait( false );

        for ( var step = 0; step < 2; step++ )
        {
            await overlay
                .Chord( PropertyNames.Equal, "ctrl", "alt" )
                .ConfigureAwait( false );
        }

        await overlay
            .Gesture( "move 640 400\ndown middle\nmove 560 360\nsleep 200\nup middle\nwarp 2 700", cancellation: cancellation )
            .ConfigureAwait( false );

        var reference = await app
            .Reference( ProtocolNames.ViewPng, cancellation )
            .ConfigureAwait( false );

        var offscreen = Path.Combine( overlay.Output, PathNames.OffscreenPng );
        File.Copy( reference.Image, offscreen, overwrite: true );
        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        var viewport = reference.State[PropertyNames.Viewport]!;
        var zoom = viewport[PropertyNames.Zoom]!.GetValue<double>( );
        var panX = viewport[PropertyNames.Pan]![PropertyNames.X]!.GetValue<double>( );
        var panY = viewport[PropertyNames.Pan]![PropertyNames.Y]!.GetValue<double>( );
        var transient = reference.State[PropertyNames.Transient]!.GetValue<bool>( );
        Proof.Require( zoom > 1 && panX < 0 && panY < 0 && !transient, $"Real input must zoom, pan and settle: zoom {zoom}, pan ({panX}, {panY})" );
        using var settled = Png.Load( await overlay
            .Screenshot( ProtocolNames.SettledPng )
            .ConfigureAwait( false ) );

        using var expected = Png.Load( offscreen );
        Compare( overlay.Output, settled, expected,
            new JsonObject
            {
                [PropertyNames.PropertyNamesZoom] = zoom,
                [PropertyNames.PropertyNamesPan] = new JsonArray( panX, panY ),
                [ToolingTokens.PropertyNames.Transient] = false,
                [ProtocolNames.DifferentPixelsBounds] = null,
                [ProtocolNames.ComparedChannels] = "RGBA",
                [ToolingTokens.ProtocolNames.PhysicalDisplay] = false
            }, "Settled zoom/pan differs from an independent sharp render at" );

        await app
            .Stop( HarnessSignal.Terminate, 5 )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// Compares a live frame with its reference over every RGBA channel, writes the difference image and result.json with the
    /// bounds of any differing pixels, and fails when there are any.
    /// </summary>
    internal static void Compare( string folder, SKBitmap live, SKBitmap expected, JsonObject facts, string failure )
    {
        var bounds = Png.DifferenceBounds( live, expected );
        Png.SaveDifference( live, expected, Path.Combine( folder, PathNames.DifferencePng ) );
        facts[ProtocolNames.DifferentPixelsBounds] = bounds is { } box ? new JsonArray( box.Left, box.Top, box.Right, box.Bottom ) : null;
        OverlayValidation.Write( Path.Combine( folder, ToolingTokens.PathNames.ResultJson ), facts );
        Proof.Require( bounds is null, $"{failure} {bounds}; see {folder}" );
    }

    /// <summary>
    /// Presents the independent render through the same half-rounded viewport the overlay uses, since the compositor resamples
    /// such viewports; the presented frame is then compared exactly rather than hiding or tolerating differences.
    /// </summary>
    private static async Task<SKBitmap> PresentReference( OwnedOverlay overlay, SKBitmap expected, CancellationToken cancellation )
    {
        var output = overlay.Output;
        var root = overlay.Options.Root;
        foreach ( var (name, xml) in Protocols )
        {
            foreach ( var (command, suffix) in new[] { (ToolingTokens.ProtocolNames.ClientHeader, "h"), (ToolingTokens.ProtocolNames.PrivateCode, "c") } )
            {
                await Checked( ToolingTokens.PathNames.WaylandScanner,
                        [command, Path.Combine( root, PathNames.WaylandProtocols, xml ), Path.Combine( output, name + PathNames.CurrentDirectory + suffix )],
                        cancellation )
                    .ConfigureAwait( false );
            }
        }

        var binary = Path.Combine( output, PathNames.ReferenceClient );
        await Checked( ToolingTokens.PathNames.Gcc, [
                ToolingTokens.CliOptions.O2, ToolingTokens.CliOptions.Wall, ToolingTokens.CliOptions.Wextra, ToolingTokens.CliOptions.Werror,
                ToolingTokens.CliOptions.I + output, ToolingTokens.CliOptions.O, binary, Path.Combine( root, PathNames.SpikesFractionalClientC ),
                .. Protocols.Select( protocol => Path.Combine( output, protocol.Name + ToolingTokens.PathNames.C ) ), ToolingTokens.CliOptions.LwaylandClient,
                CliOptions.Lm
            ], cancellation )
            .ConfigureAwait( false );

        Proof.Require( Png.Opaque( expected ), "This reference presenter requires opaque pixels" );
        var raw = Path.Combine( output, PathNames.ReferenceBgra );
        await File
            .WriteAllBytesAsync( raw, Png.Bgra( expected ), cancellation )
            .ConfigureAwait( false );

        var client = overlay.Spawn( [
            binary, WidgetCommands.Display, raw, expected.Width.ToString( CultureInfo.InvariantCulture ),
            expected.Height.ToString( CultureInfo.InvariantCulture )
        ], ProtocolNames.ReferenceClient, input: true );

        await OwnedOverlay
            .Wait( ( ) => overlay
                .Trace( ProtocolNames.ReferenceClient )
                .Contains( "DISPLAYED", StringComparison.Ordinal ), client, "Reference client", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        var presented = Png.Load( await overlay
            .Screenshot( ProtocolNames.PresentedReferencePng )
            .ConfigureAwait( false ) );

        await client
            .StandardInput.WriteAsync( "\n" )
            .ConfigureAwait( false );

        await client
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await client
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( client.ExitCode == 0, $"The reference client exited with {client.ExitCode}; see reference-client.trace" );

        return presented;
    }

    private static async Task Checked( string executable, IEnumerable<string> arguments, CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( executable, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, $"{executable} failed ({result.ExitCode}): {result.Error}" );
    }
}
