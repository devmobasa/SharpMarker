using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

/// <summary>
/// Phase 1 of the multi-monitor plan: what the owned Hyprland does with a layer surface on each of two outputs. TEST is 960×540 at
/// scale 1; SECOND is 1280×1080 pixels at scale 2, so 640×540 logical, placed 40 logical pixels to the right of TEST, which leaves a
/// gap. A pointer bound to no output moves across both. The proof records which surface receives each pointer, keyboard and
/// text-input event while the pointer crosses with and without a button held, and while keyboard interactivity moves between the
/// surfaces with a key held; it requires only what the experiment itself depends on.
/// </summary>
internal static partial class MonitorExperiment
{
    internal static readonly Proof Proof = new( ProofGroups.Spike, LocalNames.Monitors,
        "Two layer surfaces on two outputs with a gap and mixed scales: pointer crossing, keyboard transfer and text input.", [], [], [], Run );

    private const int TestWidth = 960;

    private const int TestHeight = 540;

    private const int SecondLeft = 1000;

    private const int LayoutWidth = 1640;

    private const int SecondLogicalWidth = 640;

    private const int SecondScale = 2;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, TestWidth, TestHeight, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, 1280, 1080, SecondLeft, scale: SecondScale, cancellation: cancellation )
            .ConfigureAwait( false );

        overlay.Keep( LocalNames.MonitorsJson, await overlay
            .Nested.Monitors( cancellation )
            .ConfigureAwait( false ) );

        if ( options.Compositor != "hyprland" )
        {
            await Pointer( overlay, "warp 480 270", cancellation ).ConfigureAwait( false );
        }

        System.Diagnostics.Process? ime = null;
        if ( options.Compositor != "kwin" )
        {
            ime = await StartInputMethod( overlay, cancellation ).ConfigureAwait( false );
        }

        var client = await MonitorClient
            .Start( overlay, 2, cancellation )
            .ConfigureAwait( false );

        var facts = new JsonObject
        {
            [LocalNames.Surfaces] = Surfaces( client ),
            [LocalNames.InitialKeyboard] = Keyboard( client.Events( ) ),
            [LocalNames.Picture] = await Picture( overlay, cancellation ).ConfigureAwait( false )
        };

        facts[LocalNames.HoverCrossing] = await HoverCrossing( overlay, client, cancellation )
            .ConfigureAwait( false );

        facts[LocalNames.Gap] = await Gap( overlay, client, cancellation )
            .ConfigureAwait( false );

        facts[LocalNames.HeldCrossing] = await HeldCrossing( overlay, client, cancellation )
            .ConfigureAwait( false );

        facts[LocalNames.OnDemandClicks] = await OnDemandClicks( overlay, client, cancellation )
            .ConfigureAwait( false );

        facts[LocalNames.BothExclusive] = await BothExclusive( overlay, client, cancellation )
            .ConfigureAwait( false );

        facts[LocalNames.Transfer] = await Transfer( overlay, client, cancellation )
            .ConfigureAwait( false );

        await client
            .Finish( cancellation )
            .ConfigureAwait( false );

        if ( ime is not null )
        {
            overlay.Nested.Stop( ime );
        }

        facts[LocalNames.InputMethod] = ime is null ? "The input-method-v2 fixture is unavailable on KWin." : overlay.Trace( LocalNames.Ime );

        overlay.Keep( LocalNames.EventsJson, new JsonArray( client
            .Events( )
            .Select( line => line.DeepClone( ) )
            .ToArray( ) ) );

        return facts;
    }

    /// <summary>Each surface's configured logical size and preferred scale; TEST and SECOND must differ as the layout says.</summary>
    private static JsonArray Surfaces( MonitorClient client )
    {
        var configures = client
            .Events( )
            .Where( line => MonitorClient.Name( line ) == LocalNames.Configure )
            .GroupBy( MonitorClient.Surface )
            .Select( group => group.Last( ) )
            .OrderBy( MonitorClient.Surface )
            .ToArray( );

        Proof.Require( configures.Length == 2, "Both layer surfaces must be configured." );
        Proof.Require( Number( configures[0], LocalNames.Width ) == TestWidth && Number( configures[0], LocalNames.Height ) == TestHeight,
            "TEST's surface must be 960x540 logical." );

        Proof.Require( Number( configures[1], LocalNames.Width ) == SecondLogicalWidth && Number( configures[1], LocalNames.Scale ) == SecondScale,
            "SECOND's surface must be 640 logical wide at scale 2." );

        return new JsonArray( configures
            .Select( line => line.DeepClone( ) )
            .ToArray( ) );
    }

    /// <summary>The checkout's input-method-v2 client, so the compositor routes text input; text-input enters need one.</summary>
    private static async Task<System.Diagnostics.Process> StartInputMethod( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var binary = await HelperBuilder
            .Build( overlay.Options.Root, Path.Combine( overlay.Output, PathNames.Ime ), HelperKind.Ime, cancellation )
            .ConfigureAwait( false );

        var ime = overlay.Spawn( [binary], LocalNames.Ime, new Dictionary<string, string> { [EnvironmentNames.WAYSCRIBEROWNEDPROBE] = "1" }, input: true );
        await OwnedOverlay
            .Wait( ( ) => overlay
                .Trace( LocalNames.Ime )
                .Contains( LocalNames.Ready, StringComparison.Ordinal ), ime, "Input method client", cancellation: cancellation )
            .ConfigureAwait( false );

        return ime;
    }

    /// <summary>Grim's view of the whole layout, with each surface's own tint.</summary>
    private static async Task<string> Picture( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var path = Path.Combine( overlay.Output, LocalNames.LayoutPng );
        if ( overlay.Options.Compositor == "kwin" )
        {
            try
            {
                await Compositors.KwinScreenshot.Capture( overlay, path, null, cancellation ).ConfigureAwait( false );
            }
            catch ( Tmds.DBus.Protocol.DBusErrorReplyException error )
            {
                return "Unavailable on virtual QPainter: " + error.Message;
            }

            return Path.GetFileName( path );
        }

        var grim = await ToolProcess
            .Run( PathNames.Grim, [path], overlay.Nested.Root, overlay.Environment, TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( grim.ExitCode == 0, "grim failed: " + grim.Error );

        return Path.GetFileName( path );
    }

    /// <summary>Moving from TEST to SECOND with no button held must leave the first surface and enter the second.</summary>
    private static async Task<JsonObject> HoverCrossing( OwnedOverlay overlay, MonitorClient client, CancellationToken cancellation )
    {
        await Pointer( overlay, "move 480 270\nsleep 150", cancellation )
            .ConfigureAwait( false );

        var mark = await client
            .Mark( cancellation )
            .ConfigureAwait( false );

        await Pointer( overlay, "move 1320 270\nsleep 150", cancellation )
            .ConfigureAwait( false );

        var events = await client
            .Since( mark, cancellation )
            .ConfigureAwait( false );

        var focus = Focus( events, LocalNames.PointerEnter, LocalNames.PointerLeave );
        Proof.Require( Joined( focus ) == "leave 0, enter 1", "Hovering across must leave TEST's surface and enter SECOND's, not " + Joined( focus ) );

        return new JsonObject
        {
            [LocalNames.Focus] = focus,
            [LocalNames.Entered] = Positions( events, LocalNames.PointerEnter )
        };
    }

    /// <summary>Where the compositor puts the cursor when it is sent into the gap between the outputs.</summary>
    private static async Task<JsonNode?> Gap( OwnedOverlay overlay, MonitorClient client, CancellationToken cancellation )
    {
        var mark = await client.Mark( cancellation ).ConfigureAwait( false );
        await Pointer( overlay, "move 980 270\nsleep 150", cancellation )
            .ConfigureAwait( false );

        if ( overlay.Options.Compositor == "hyprland" )
        {
            return await overlay.Query( LocalNames.Cursorpos ).ConfigureAwait( false );
        }

        var events = await client.Since( mark, cancellation ).ConfigureAwait( false );

        return new JsonObject
        {
            ["native_cursor_query"] = "Unavailable: the compositor has no cursor-position IPC query",
            ["focus"] = Focus( events, LocalNames.PointerEnter, LocalNames.PointerLeave ),
            ["positions"] = Positions( events, LocalNames.PointerEnter, LocalNames.PointerMotion )
        };
    }

    private static Task Pointer( OwnedOverlay overlay, string script, CancellationToken cancellation ) =>
        overlay.Gesture( script, LayoutWidth, TestHeight, cancellation, desktop: true );

    /// <summary>Pointer focus changes in order: <c>enter N</c> and <c>leave N</c> for surface N.</summary>
    private static JsonArray Focus( IEnumerable<JsonObject> events, string enter, string leave ) => new( events
        .Where( line => MonitorClient.Name( line ) == enter || MonitorClient.Name( line ) == leave )
        .Select( line => JsonValue.Create( (MonitorClient.Name( line ) == enter ? "enter " : "leave ") + MonitorClient.Surface( line ) ) )
        .ToArray<JsonNode?>( ) );

    private static JsonArray Positions( IEnumerable<JsonObject> events, params string[] names ) => new( events
        .Where( line => names.Contains( MonitorClient.Name( line ) ) )
        .Select( line => line.DeepClone( ) )
        .ToArray( ) );

    /// <summary>The keyboard focus changes among events, in the same notation as pointer focus.</summary>
    private static JsonArray Keyboard( IEnumerable<JsonObject> events ) => Focus( events, LocalNames.KeyboardEnter, LocalNames.KeyboardLeave );

    private static double Number( JsonObject line, string name ) => line[name]!.GetValue<double>( );

    private static string Joined( JsonArray focus ) => string.Join( ", ", focus.Select( change => change!.GetValue<string>( ) ) );
}
