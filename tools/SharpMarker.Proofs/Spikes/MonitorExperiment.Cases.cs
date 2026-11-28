using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Spikes;

/// <summary>The experiment's crossing and keyboard cases; each records what happened without requiring one answer.</summary>
internal static partial class MonitorExperiment
{
    /// <summary>Press at 800,270 on TEST, drag through the gap, release at 1320,270 on SECOND.</summary>
    private const string Drag = "move 800 270\nsleep 150\ndown\nsleep 60\npath 850,270 900,270 950,270 980,270 1020,270 1100,270 1320,270\n" +
                                "sleep 150\nup\nsleep 150";

    /// <summary>
    /// A press on TEST, a drag through the gap onto SECOND, and the release there. Records which surface had the motion while the
    /// button was held, how far beyond TEST's width its coordinates went, where the release arrived and when SECOND was entered.
    /// </summary>
    private static async Task<JsonObject> HeldCrossing( OwnedOverlay overlay, MonitorClient client, CancellationToken cancellation )
    {
        var mark = await client
            .Mark( cancellation )
            .ConfigureAwait( false );

        await Pointer( overlay, Drag, cancellation )
            .ConfigureAwait( false );

        var events = await client
            .Since( mark, cancellation )
            .ConfigureAwait( false );

        var buttons = events
            .Where( line => MonitorClient.Name( line ) == LocalNames.PointerButton )
            .ToArray( );

        Proof.Require( buttons.Length == 2, $"The drag must give one press and one release, not {buttons.Length} button events." );
        var held = HeldMotion( events );

        var pressedAt = events
            .Take( IndexOf( events, buttons[0] ) )
            .LastOrDefault( line => MonitorClient.Name( line ) == LocalNames.PointerMotion );

        return new JsonObject
        {
            [LocalNames.Press] = MonitorClient.Surface( buttons[0] ),
            [LocalNames.PressedAt] = pressedAt?.DeepClone( ),
            [LocalNames.Release] = MonitorClient.Surface( buttons[1] ),
            [LocalNames.MotionSurfaces] = new JsonArray( held
                .Select( MonitorClient.Surface )
                .Distinct( )
                .Select( surface => JsonValue.Create( surface ) )
                .ToArray<JsonNode?>( ) ),
            [LocalNames.FurthestX] = held.Length == 0 ? null : held.Max( line => Number( line, LocalNames.X ) ),
            [LocalNames.Focus] = Focus( events, LocalNames.PointerEnter, LocalNames.PointerLeave ),
            [LocalNames.FocusDuringHold] = Focus( Between( events, buttons ), LocalNames.PointerEnter, LocalNames.PointerLeave )
        };
    }

    /// <summary>Motion between the press and the release.</summary>
    private static JsonObject[] HeldMotion( IReadOnlyList<JsonObject> events ) => Between( events, events
            .Where( line => MonitorClient.Name( line ) == LocalNames.PointerButton )
            .ToArray( ) )
        .Where( line => MonitorClient.Name( line ) == LocalNames.PointerMotion )
        .ToArray( );

    private static IEnumerable<JsonObject> Between( IReadOnlyList<JsonObject> events, JsonObject[] buttons )
    {
        var from = IndexOf( events, buttons[0] );
        var to = IndexOf( events, buttons[^1] );

        return events
            .Skip( from + 1 )
            .Take( to - from - 1 );
    }

    private static int IndexOf( IReadOnlyList<JsonObject> events, JsonObject line )
    {
        for ( var index = 0; index < events.Count; index++ )
        {
            if ( ReferenceEquals( events[index], line ) )
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>With both surfaces on-demand, a click on each in turn: does keyboard focus follow the click?</summary>
    private static async Task<JsonObject> OnDemandClicks( OwnedOverlay overlay, MonitorClient client, CancellationToken cancellation )
    {
        var second = await Clicked( overlay, client, "click 1320 270", cancellation )
            .ConfigureAwait( false );

        var test = await Clicked( overlay, client, "click 480 270", cancellation )
            .ConfigureAwait( false );

        return new JsonObject { [LocalNames.ClickSecond] = second, [LocalNames.ClickTest] = test };
    }

    private static async Task<JsonArray> Clicked( OwnedOverlay overlay, MonitorClient client, string script, CancellationToken cancellation )
    {
        var mark = await client
            .Mark( cancellation )
            .ConfigureAwait( false );

        await Pointer( overlay, script + "\nsleep 150", cancellation )
            .ConfigureAwait( false );

        return Keyboard( await client
            .Since( mark, cancellation )
            .ConfigureAwait( false ) );
    }

    /// <summary>Both surfaces exclusive, which the protocol leaves unspecified: who gets the keys, and does a click change it?</summary>
    private static async Task<JsonObject> BothExclusive( OwnedOverlay overlay, MonitorClient client, CancellationToken cancellation )
    {
        var mark = await client
            .Mark( cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 0 exclusive", cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 1 exclusive", cancellation )
            .ConfigureAwait( false );

        var claimed = Keyboard( await client
            .Since( mark, cancellation )
            .ConfigureAwait( false ) );

        var clickedSecond = await Clicked( overlay, client, "click 1320 270", cancellation )
            .ConfigureAwait( false );

        var clickedTest = await Clicked( overlay, client, "click 480 270", cancellation )
            .ConfigureAwait( false );

        return new JsonObject { [LocalNames.Claimed] = claimed, [LocalNames.ClickSecond] = clickedSecond, [LocalNames.ClickTest] = clickedTest };
    }

    /// <summary>
    /// TEST exclusive and SECOND none, then a key held while the claim moves: TEST none, SECOND exclusive. Records the focus change, the
    /// keys the enter reported, which surface the release reached, and whether text input followed the keyboard.
    /// </summary>
    private static async Task<JsonObject> Transfer( OwnedOverlay overlay, MonitorClient client, CancellationToken cancellation )
    {
        await client
            .Send( "keyboard 1 none", cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 0 exclusive", cancellation )
            .ConfigureAwait( false );

        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( "down X" )
            .ConfigureAwait( false );

        var mark = await client
            .Mark( cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 0 none", cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 1 exclusive", cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( "up X" )
            .ConfigureAwait( false );

        var events = await client
            .Since( mark, cancellation )
            .ConfigureAwait( false );

        var claimFirst = await ClaimBeforeRelease( client, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Finish( )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.Focus] = Keyboard( events ),
            [LocalNames.ClaimFirst] = claimFirst,
            [LocalNames.Enters] = Positions( events, LocalNames.KeyboardEnter ),
            [LocalNames.Keys] = Positions( events, LocalNames.KeyboardKey ),
            [LocalNames.TextInput] = Focus( events, LocalNames.TextEnter, LocalNames.TextLeave )
        };
    }

    /// <summary>The claim moved back the other way round: TEST exclusive first, then SECOND none, so two claims overlap briefly.</summary>
    private static async Task<JsonArray> ClaimBeforeRelease( MonitorClient client, CancellationToken cancellation )
    {
        var mark = await client
            .Mark( cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 0 exclusive", cancellation )
            .ConfigureAwait( false );

        await client
            .Send( "keyboard 1 none", cancellation )
            .ConfigureAwait( false );

        return Positions( await client
            .Since( mark, cancellation )
            .ConfigureAwait( false ), LocalNames.KeyboardEnter, LocalNames.KeyboardLeave );
    }

    private static class LocalNames
    {
        internal const string BothExclusive = "both_exclusive";

        internal const string Claimed = "claimed";

        internal const string ClaimFirst = "claim_before_release";

        internal const string ClickSecond = "click_second";

        internal const string ClickTest = "click_test";

        internal const string Configure = "configure";

        internal const string Cursorpos = "cursorpos";

        internal const string Entered = "entered";

        internal const string Enters = "enters";

        internal const string EventsJson = "events.json";

        internal const string Focus = "focus";

        internal const string FocusDuringHold = "focus_during_hold";

        internal const string FurthestX = "furthest_x";

        internal const string Gap = "gap_cursor";

        internal const string Height = "height";

        internal const string HeldCrossing = "held_crossing";

        internal const string HoverCrossing = "hover_crossing";

        internal const string Ime = "ime";

        internal const string InitialKeyboard = "initial_keyboard";

        internal const string InputMethod = "input_method";

        internal const string KeyboardEnter = "keyboard.enter";

        internal const string KeyboardKey = "keyboard.key";

        internal const string KeyboardLeave = "keyboard.leave";

        internal const string Keys = "keys";

        internal const string LayoutPng = "layout.png";

        internal const string MonitorsJson = "monitors.json";

        internal const string Monitors = "monitors";

        internal const string MotionSurfaces = "motion_surfaces";

        internal const string OnDemandClicks = "on_demand_clicks";

        internal const string Picture = "picture";

        internal const string PointerButton = "pointer.button";

        internal const string PointerEnter = "pointer.enter";

        internal const string PointerLeave = "pointer.leave";

        internal const string PointerMotion = "pointer.motion";

        internal const string Press = "press";

        internal const string Ready = "ready";

        internal const string PressedAt = "pressed_at";

        internal const string Release = "release";

        internal const string Scale = "scale";

        internal const string Second = "SECOND";

        internal const string Surfaces = "surfaces";

        internal const string TextEnter = "text.enter";

        internal const string TextInput = "text_input";

        internal const string TextLeave = "text.leave";

        internal const string Transfer = "keyboard_transfer";

        internal const string Width = "width";

        internal const string X = "x";
    }
}
