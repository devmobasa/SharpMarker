using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Characterizes every busy and admission rule while one operation slot runs. Each probe builds its situation, makes one slot
/// busy through the operation policy and then asks one production path: command availability, a command or context start,
/// the toolbar and panel busy keys, the session panel, the canvas menu and Escape. The idle answers are the baseline; each busy
/// slot lists only the answers that differ from it. <see cref="Original"/> holds the answers of the separate busy lists before
/// <see cref="OperationPolicy"/> replaced them; <see cref="Changes"/> lists every answer changed since then, with its reason.
/// </summary>
public sealed class OperationPolicyCharacterizationTests
{
    private const string Finish = "Finish the current operation first";

    private static readonly string[] Commands =
    [
        "capture_full_screen", "save_canvas_png", "review_canvas_png", "import_image_scene", "paste_image_scene", "insert_image_object",
        "capture_region_object", "paste_shapes", "open_configurator", "open_about"
    ];

    private static readonly string[] Starts =
    [
        "capture_full_screen", "save_canvas_png", "review_canvas_png", "paste_image_scene", "paste_shapes", "insert_image_object",
        "open_configurator", "open_about"
    ];

    public static TheoryData<OperationSlot> Slots { get; } = [.. Enum.GetValues<OperationSlot>( )];

    /// <summary>Capture, export, review and image import refuse every pixel command and every companion or session-file start.</summary>
    private static readonly string[] Document =
    [
        "available:capture_full_screen=" + Finish, "available:capture_region_object=" + Finish, "available:import_image_scene=" + Finish,
        "available:insert_image_object=" + Finish, "available:paste_image_scene=" + Finish, "available:paste_shapes=" + Finish,
        "available:review_canvas_png=" + Finish, "available:save_canvas_png=" + Finish, "session-panel=disabled",
        "start:capture_full_screen=refused: " + Finish, "start:insert_image_object=refused: " + Finish, "start:open_about=refused: " + Finish,
        "start:open_configurator=refused: " + Finish, "start:paste_image_scene=refused: " + Finish, "start:paste_shapes=refused: " + Finish,
        "start:retry_image_object=refused: " + Finish, "start:review_canvas_png=refused: " + Finish, "start:save_canvas_png=refused: " + Finish,
        "share-row=disabled", "toolbar=busy"
    ];

    /// <summary>A companion window or a session-file operation refuses another of them and the session panel.</summary>
    private static readonly string[] Overlay =
    [
        "session-panel=disabled", "start:open_about=refused: " + Finish, "start:open_configurator=refused: " + Finish, "toolbar=busy"
    ];

    /// <summary>The answers recorded before the single policy, keyed by the old slot names.</summary>
    private static readonly IReadOnlyDictionary<string, string[]> Original = new Dictionary<string, string[]>
    {
        ["capture"] = [.. Document, "menu=blocked"],
        ["export"] = [.. Document, "escape=cancels", "menu=blocked"],
        ["review"] = Document,
        ["review-delivery"] = ["review-delivery=refused"],
        ["review-cut"] = [],
        ["import"] = Document,
        ["pdf-import"] = Document,
        ["replay-export"] = [],
        ["shape-clipboard"] = ["start:insert_image_object=refused: The clipboard is still busy", "start:paste_shapes=refused: The clipboard is still busy"],
        ["decode"] = ["decode=started, replaced"],
        ["object-decode"] = ["object-decode=refused"],
        ["zoom"] = ["zoom=started, replaced"],

        // Escape on an idle canvas exits the overlay, which falls back to Secure redaction and cancels the freeze.
        ["redaction-freeze"] = ["escape=cancels", "redaction=queued: Redaction queued while the desktop freezes…"],
        ["color-sample"] = ["eyedropper=refused"],
        ["color-copy"] = ["color-copy=refused"],
        ["color-paste"] = ["color-paste=refused"],
        ["text-copy"] = ["text-copy=refused"],
        ["text-paste"] = ["text-paste=refused"],
        ["session-file"] = Overlay,
        ["configurator"] = Overlay,
        ["about"] = Overlay,

        // Added after the single policy: a running text recognition holds nothing, so no other answer changes.
        ["text-recognition"] = [],

        // Opening a folder also holds no drawing or companion resources.
        ["capture-folder"] = [],
        ["update-check"] = [],

        // A tray link holds the overlay's foreground while the desktop may ask which application opens it, as a companion window does.
        ["tray-link"] = Overlay,
        ["recording-start"] = Overlay,
        ["recording-finish"] = []
    };

    private const string MenuReason = "The canvas asks whether a document operation runs, as command availability does. Not visible: review " +
                                      "preparation and image import show a modal progress panel that takes the pointer first.";

    private const string PasteReason = "A paste belongs to the session it was started in, so a session file action waits for it.";

    /// <summary>Every answer changed since the single policy, with its reason.</summary>
    private static readonly IReadOnlyDictionary<OperationSlot, (string Answer, string Reason)[]> Changes =
        new Dictionary<OperationSlot, (string Answer, string Reason)[]>
        {
            [OperationSlot.Review] = [("menu=blocked", MenuReason)],
            [OperationSlot.Import] = [("menu=blocked", MenuReason)],
            [OperationSlot.PdfImport] = [("menu=blocked", MenuReason)],
            [OperationSlot.ShapeClipboard] = [("session-panel=disabled", PasteReason)]
        };

    [Fact]
    public void IdleAnswersAreTheBaseline( )
    {
        var idle = string.Join( "; ", Probes( )
            .Select( probe => probe.Name + "=" + probe.Answer( null ) ) );

        Assert.Equal(
            "available:capture_full_screen=yes; available:save_canvas_png=yes; available:review_canvas_png=yes; " +
            "available:import_image_scene=yes; available:paste_image_scene=yes; available:insert_image_object=yes; " +
            "available:capture_region_object=yes; available:paste_shapes=yes; available:open_configurator=yes; available:open_about=yes; " +
            "start:capture_full_screen=started; start:save_canvas_png=started; start:review_canvas_png=started; start:paste_image_scene=started; " +
            "start:paste_shapes=started; start:insert_image_object=started; start:open_configurator=started; start:open_about=started; " +
            "start:retry_image_object=started; toolbar=idle; session-panel=enabled; share-row=enabled; menu=opens; escape=none; " +
            "decode=started; object-decode=started; zoom=started; eyedropper=started; color-copy=started; color-paste=started; " +
            "text-copy=started; text-paste=started; redaction=started; review-delivery=started", idle );
    }

    [Theory]
    [MemberData( nameof( Slots ) )]
    public void EachBusySlotChangesOnlyTheListedAnswers( OperationSlot slot )
    {
        var changed = Probes( )
            .Select( probe => (probe.Name, Idle: probe.Answer( null ), Busy: probe.Answer( slot )) )
            .Where( answer => answer.Idle != answer.Busy )
            .Select( answer => answer.Name + "=" + answer.Busy );

        var expected = Original[OperationSpecs.For( slot )
                .Name]
            .Concat( Changes
                .GetValueOrDefault( slot, [] )
                .Select( change => change.Answer ) );

        Assert.Equal( expected.Order( StringComparer.Ordinal ), changed.Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void EveryChangeIsANewAnswerWithAReason( )
    {
        foreach ( var (slot, changes) in Changes )
        {
            foreach ( var (answer, reason) in changes )
            {
                Assert.DoesNotContain( answer, Original[OperationSpecs.For( slot )
                    .Name] );

                Assert.False( string.IsNullOrWhiteSpace( reason ) );
            }
        }
    }

    /// <summary>One question: the setup builds the situation, the slot is made busy after it, and the act asks the production path.</summary>
    private sealed record Probe( string Name, Func<Scenario> Setup, Func<Scenario, string> Act )
    {
        internal string Answer( OperationSlot? busy )
        {
            var scenario = Setup( )
                .Advance( 7_000 );

            if ( busy is { } slot )
            {
                Assert.True( scenario.App.State.Operations.Admit( slot, UiText.English.Operations )
                    .Accepted );
            }

            scenario.Effects.Clear( );

            return Act( scenario );
        }
    }

    private static IEnumerable<Probe> Probes( )
    {
        foreach ( var command in Commands )
        {
            yield return new( "available:" + command, ( ) => Scenario.Start( ),
                s => s.App.Availability( command ) is { Available: false } refused ? refused.Text ?? refused.Reason.ToString( ) : "yes" );
        }

        foreach ( var command in Starts )
        {
            yield return new( "start:" + command, ( ) => Scenario.Start( ), s => Start( s, scenario => scenario.Command( command ) ) );
        }

        yield return new( "start:retry_image_object", ( ) => Scenario
            .Start( session: ImageEditingTests.ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects ), s => Start( s, scenario => scenario.Command( CommandNames.RetryImageObject ) ) );

        yield return new( "toolbar", ( ) => Scenario.Start( ), s => s.App.Widgets.OperationBusy ? "busy" : "idle" );
        yield return new( "session-panel", SessionPanel, s => s
            .App.Build( )
            .Any( node => node.Payload is WidgetVisual { Label: "Open…", Enabled: true } )
            ? "enabled"
            : "disabled" );

        yield return new( "share-row", SharePane, s => s
            .App.Build( )
            .Any( node => node.Payload is WidgetVisual { Label: "Save canvas PNG", Enabled: true } )
            ? "enabled"
            : "disabled" );

        yield return new( "menu", ( ) => Scenario.Start( ), s => s
            .Press( 700, 500, button: MouseButton.Right )
            .Release( button: MouseButton.Right )
            .Surfaces.Contains( TestSurfaceNames.Menu )
            ? "opens"
            : "blocked" );

        yield return new( "escape", ( ) => Scenario.Start( ), s => s
            .Key( TestKeys.Escape )
            .Effects.Any( effect => effect is CancelOperation )
            ? "cancels"
            : "none" );

        yield return new( "decode", ( ) => Scenario.Start( ), s => Replaced( s, s.App.DecodeBackground( new( new string( 'a', 64 ) ) )
            .Effects ) );

        yield return new( "object-decode", ( ) => Scenario.Start( ), s => Replaced( s, s.App.DecodeObject( new( new string( 'a', 64 ) ) )
            .Effects ) );

        yield return new( "zoom", ( ) => Scenario.Start( ), s => Replaced( s, [
            .. s.Command( CommandNames.ZoomIn )
                .Effects
        ] ) );

        yield return new( "eyedropper", Picker, s => Replaced( s, s.App.BeginEyedropper( )
            .Effects ) );

        yield return new( "color-copy", Picker, s => Start( s, scenario => scenario.Key( TestKeys.CtrlC ) ) );
        yield return new( "color-paste", Picker, s => Start( s, scenario => scenario.Key( TestKeys.CtrlV ) ) );
        yield return new( "text-copy", ( ) => Draft( )
            .Text( "copy" )
            .Key( TestKeys.CtrlA ), s => Start( s, scenario => scenario.Key( TestKeys.CtrlC ) ) );

        yield return new( "text-paste", Draft, s => Start( s, scenario => scenario.Key( TestKeys.CtrlV ) ) );
        yield return new( "redaction", ( ) => Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur ), s => Start( s, scenario => scenario
            .Press( 220, 200 )
            .Move( 320, 260 )
            .Release( ), "queued" ) );

        yield return new( "review-delivery", Review, s => Start( s, scenario => scenario.Key( TestKeys.Enter ) ) );
    }

    private static Scenario Draft( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterTextMode )
        .Press( 200, 200 )
        .Release( );

    private static Scenario Picker( )
    {
        var scenario = Scenario.Start( );
        scenario.App.OpenColorPicker( );

        return scenario;
    }

    /// <summary>The share pane is built once while idle, so a later answer shows whether its cached rows notice the operation.</summary>
    private static Scenario SharePane( )
    {
        var scenario = Scenario.Start( );
        scenario.App.Widgets.OpenCanvasMenuPane( "share" );
        scenario.App.Build( );

        return scenario;
    }

    private static Scenario SessionPanel( )
    {
        var scenario = Scenario.Start( );
        scenario.App.ConfigureSessions( new( "Characterized", FileOperationsAvailable: true ) );

        return scenario.Command( CommandNames.OpenSessionPanel );
    }

    private static Scenario Review( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.ReviewCanvasPng );

        var preparation = Assert.Single( scenario.Effects.OfType<StartReviewPreparation>( ) );

        return scenario.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
    }

    /// <summary>Whether the action asked a worker to start; otherwise the notice it left, if any.</summary>
    private static string Start( Scenario scenario, Func<Scenario, Scenario> act, string refused = "refused" )
    {
        act( scenario );
        if ( scenario.Effects.Any( StartsWorker ) )
        {
            return "started";
        }

        return scenario.App.State.Notices.Text is { } notice ? refused + ": " + notice : refused;
    }

    private static string Replaced( Scenario scenario, IEnumerable<Effect> effects )
    {
        var list = effects.ToArray( );
        if ( !list.Any( StartsWorker ) && !scenario.Surfaces.Contains( TestSurfaceNames.Eyedropper ) )
        {
            return "refused";
        }

        return list.Any( effect => effect is CancelOperation ) ? "started, replaced" : "started";
    }

    /// <summary>Every effect that starts an operation is an operation request.</summary>
    private static bool StartsWorker( Effect effect ) => effect is OperationRequest;
}
