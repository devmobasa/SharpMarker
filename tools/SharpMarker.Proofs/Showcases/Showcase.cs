using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Showcases;

/// <summary>Short, captioned recordings of real input and rendered output in the existing owned compositor harness.</summary>
internal sealed partial class Showcase( OwnedOverlay overlay, OverlayApp app, FrameRecorder recorder, CancellationToken cancellation )
{
    internal static readonly Proof[] Proofs =
    [
        Make( ProtocolNames.BoardPeek, demo => demo.Boards( ) ),
        Make( ProtocolNames.ControlsDodge, demo => demo.Dodge( ) ),
        Make( ProtocolNames.StrokeHalo, demo => demo.Halo( ) ),
        Make( ProtocolNames.FontPicker, demo => demo.Fonts( ) ),
        Make( ProtocolNames.CaptureReview, demo => demo.Capture( ) ),
        Make( ProtocolNames.CommandPalette, demo => demo.CommandPalette( ) ),
        Make( ProtocolNames.FindText, demo => demo.FindText( ) ),
        Make( ProtocolNames.RtlText, demo => new RtlTextShowcase( demo, demo.Overlay, demo.Application ).Run( ) ),
        Make( ProtocolNames.MarkdownLists, demo => new MarkdownListsShowcase( demo, overlay: demo.Overlay, app: demo.Application ).Run( ) ),
        Make( ProtocolNames.PaletteSteps, demo => demo.PaletteSteps( ) ),
        Make( ProtocolNames.Motion, demo => demo.Motion( ) )
    ];

    private double _begin;

    private int _x = 1120;

    private int _y = 650;

    internal OwnedOverlay Overlay => overlay;

    private OverlayApp Application => app;

    internal static Proof Make( string name, Func<Showcase, Task> scene ) => new( ProofGroups.Showcase, name,
        "Record a captioned " + name + " GIF using only an owned output.", [ProofOptions.AppOption], [], [],
        ( options, cancellation ) => Run( options, name, scene, cancellation ) );

    private static async Task<JsonObject> Run( ProofOptions options, string name, Func<Showcase, Task> scene, CancellationToken cancellation )
    {
        // Refuse reuse before launching any application or compositor.
        Proof.Require( !Directory.Exists( Path.Combine( options.Output, LocalNames.Frames ) ), "Use a fresh showcase output folder." );
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, ShowcaseScale( name ), cancellation: cancellation )
            .ConfigureAwait( false );

        await ShowcaseDesktop.Show( overlay, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Eval( "hl.config({cursor={invisible=false,inactive_timeout=0}})" )
            .ConfigureAwait( false );

        var config = Configuration( overlay, name );
        var extra = ShowcaseClipboard.Environment( overlay, name );
        var app = await overlay
            .Launch( "showcase", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], extra, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 1120 650", cancellation )
            .ConfigureAwait( false );

        await using var recorder = new FrameRecorder( Path.Combine( options.Output, LocalNames.Frames ),
            ( path, stop ) => overlay.Screenshot( path, stop, compression: 1 ),
            framesPerSecond: name == ProtocolNames.CommandPalette || ShowcaseChapters.Contains( name ) ? 30 : 12, cancellation: cancellation );

        var showcase = new Showcase( overlay, app, recorder, cancellation );
        await scene( showcase )
            .ConfigureAwait( false );

        await recorder
            .Stop( )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        var facts = await showcase
            .Finish( options.Output, name )
            .ConfigureAwait( false );

        facts[ProtocolNames.OwnedOutput] = "TEST";
        facts[LocalNames.FakeClipboard] = name is ProtocolNames.CaptureReview or ProtocolNames.MarkdownLists;

        return facts;
    }

    /// <summary>Find text records at 5/4, so its small find bar reads at GIF size; the others keep their original scale.</summary>
    private static double ShowcaseScale( string name ) => ShowcaseChapters.Contains( name ) ? ChapterScale : 1;

    internal void Begin( string text )
    {
        _begin = recorder.Elapsed;
        Caption( text );
    }

    internal void Caption( string text ) => recorder.Annotate( text );

    internal Task Pause( int milliseconds = 900 ) => Task.Delay( milliseconds, cancellation );

    internal Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string message ) =>
        app.SnapshotUntil( condition, message, cancellation: cancellation );

    internal async Task Move( int x, int y, int milliseconds = 500 )
    {
        await overlay
            .Point( Motion( _x, _y, x, y, milliseconds ), cancellation )
            .ConfigureAwait( false );

        (_x, _y) = (x, y);
    }

    /// <summary>Smoothstep motion, paced at 50 Hz by the owned virtual pointer, ending at the exact destination.</summary>
    internal static string Motion( int fromX, int fromY, int toX, int toY, int milliseconds )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( milliseconds );
        var steps = Math.Max( 1, milliseconds / 20 );
        var script = new StringBuilder( );
        for ( var index = 1; index <= steps; index++ )
        {
            var t = index / ( double ) steps;
            var eased = t * t * (3 - 2 * t);
            var x = ( int ) Math.Round( fromX + (toX - fromX) * eased );
            var y = ( int ) Math.Round( fromY + (toY - fromY) * eased );
            script.Append( CultureInfo.InvariantCulture, $"warp {x} {y}\nsleep {milliseconds / steps}\n" );
        }

        return script.ToString( );
    }

    private async Task Click( JsonNode node )
    {
        var (x, y) = OwnedOverlay.Center( node );
        await Move( x, y )
            .ConfigureAwait( false );

        await overlay
            .Point( "down\nup", cancellation )
            .ConfigureAwait( false );
    }

    private async Task Stroke( int x, int y, int endX, int endY, int milliseconds = 800 )
    {
        await Move( x, y, 250 )
            .ConfigureAwait( false );

        await overlay
            .Point( "down", cancellation )
            .ConfigureAwait( false );

        await Move( endX, endY, milliseconds )
            .ConfigureAwait( false );

        await overlay
            .Point( "up", cancellation )
            .ConfigureAwait( false );
    }

    private static string Configuration( OwnedOverlay overlay, string name ) => overlay.Config( LocalNames.ShowcaseJson,
        new JsonObject
        {
            [ToolingTokens.PropertyNames.SchemaVersion] = 1,
            [PropertyNames.Overlay] =
                new JsonObject
                {
                    [PropertyNames.DefaultMode] =
                        name is ProtocolNames.BoardPeek or ProtocolNames.FontPicker || ShowcaseChapters.Contains( name ) ? "whiteboard" :
                        name is ProtocolNames.CommandPalette or ProtocolNames.BoardsKeyboard ? "blackboard" : "transparent",
                    [PropertyNames.OnboardingHints] = false,
                    [ToolingTokens.PropertyNames.PreferredOutput] = "TEST"
                },
            [PropertyNames.Drawing] =
                new JsonObject
                {
                    [PropertyNames.DefaultThickness] = name == ProtocolNames.StrokeHalo ? 20 : 6,
                    [PropertyNames.StrokeHalo] = name == ProtocolNames.StrokeHalo ? "auto" : "off",
                    [PropertyNames.DefaultColor] = name == ProtocolNames.StrokeHalo ? "black" : "red",
                    [PropertyNames.FontSize] = name == ProtocolNames.MarkdownLists ? MarkdownListsShowcase.FontSize : 44
                },
            [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
            [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
            [PropertyNames.Capture] = new JsonObject
            {
                [ToolingTokens.PropertyNames.AllowPortalFallback] = false,
                [ToolingTokens.PropertyNames.CopyToClipboard] = false,
                [ToolingTokens.PropertyNames.ScreenshotDirectory] = overlay.Private( "TMPDIR", "captures" ),
                [PropertyNames.FilenameTemplate] = "showcase"
            }
        } );
}

file static class LocalNames
{
    internal const string FakeClipboard = "fake_clipboard";

    internal const string Frames = "frames";

    internal const string ShowcaseJson = "showcase.json";
}
