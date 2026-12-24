using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed partial class SetAsideStateTests
{
    /// <summary>The start of a reason that nobody has given yet: the row says what the code does today.</summary>
    private const string NotDecided = "not decided";

    private const string ToolChoice = "A tool choice kept beside the session, given back with the rest of the tools when the drawing returns.";

    private const string PresetChoice = "The practice board lets the user choose, change and turn off a preset, so it gives back the preset from " +
        "before it and the tools that preset replaced, unless the preset was deleted meanwhile. A question refuses to choose a preset, and styling " +
        "its marks forgets none, so it has nothing to give back.";

    private const string SavedLibrary = "Part of the saved style library, which is the same for every drawing.";

    private const string OverlayChoice = "How the overlay shows, whatever drawing is on it.";

    private const string SavedSwitch = "The switch is saved as the user's preference, so the practice board keeps it. A question refuses it and " +
        "puts back what was on, or what a changed setting asks for.";

    private const string PreviewOnly = "A preview of a choice under way, which ends with the panel or the edit that shows it.";

    private static Row[] Table => [.. ToolRows, .. CanvasRows, .. OverlayRows, .. ElsewhereRows, .. NotEditingRows];

    private static Row[] ToolRows =>
    [
        new( nameof( AppState.EraserMode ), Answer.GivenBack, Answer.GivenBack, static s => s.App.State.EraserMode,
            static s => s.Command( CommandNames.EraserModeObject ), static s => s.Command( CommandNames.EraserModePixel ), ToolChoice ),
        new( nameof( AppState.EraserShape ), Answer.GivenBack, Answer.Stays, static s => s.App.State.EraserShape,
            static s => s.Command( CommandNames.EraserShapeRound ), static s => s.Command( CommandNames.EraserShapeRectangle ),
            $"{NotDecided} - the choice is kept beside the session, so the one made on the practice board stays, while a question gives back " +
            "the one from before. A changed setting wins in both." ),
        new( nameof( AppState.StickyNoteMode ), Answer.GivenBack, Answer.GivenBack, static s => s.App.State.StickyNoteMode,
            static s => s.Command( CommandNames.EnterRectangleMode ), static s => s.Command( CommandNames.EnterStickyNoteMode ), ToolChoice ),
        new( nameof( AppState.NextNoteColor ), Answer.GivenBack, Answer.GivenBack, static s => s.App.State.NextNoteColor,
            static s => s.Command( CommandNames.NoteColorBlue ), static s => s.Command( CommandNames.NoteColorPink ), ToolChoice ),
        new( nameof( AppState.SpotlightMagnification ), Answer.GivenBack, Answer.Stays, static s => s.App.State.SpotlightMagnification,
            static s => Magnify( s, CommandNames.IncreaseSpotlightMagnification, 1 ),
            static s => Magnify( s, CommandNames.DecreaseSpotlightMagnification, -1 ),
            $"{NotDecided} - the practice board keeps it, and a question refuses to change it. A changed setting wins in both." ),
        new( nameof( AppState.PenBeforeBoards ), Answer.Stays, Answer.GivenBack, static s => s.App.State.PenBeforeBoards,
            static s => TakePenToABoard( s, CommandNames.SetColorBlue, DrawingColors.Named( "blue" ) ),
            static s => TakePenToABoard( s, CommandNames.SetColorGreen, DrawingColors.Named( "green" ) ),
            "A question refuses the commands that show another board, so it does not save the colour." )
    ];

    private static Row[] CanvasRows =>
    [
        new( nameof( AppState.Selection ), Answer.GivenBack, Answer.Reset, static s => string.Join( ' ', s.App.State.Selection ),
            static s => s.Command( CommandNames.EnterPenMode ), SelectInk, "The practice board clears it at both ends, as a change of page does." ),
        new( nameof( AppState.Primary ), Answer.GivenBack, Answer.Reset, static s => s.App.State.Primary,
            static s => s.Command( CommandNames.EnterPenMode ), SelectInk, "Goes with the selection." ),
        new( nameof( AppState.Viewport ), Answer.GivenBack, Answer.Reset, ReadView, static s => Zoom( s, zoomed: false ), static s => Zoom( s, zoomed: true ),
            "The practice board resets the view at both ends. A question resets it only when the size changed or the frozen picture is gone." ),
        new( nameof( AppState.Freeze ), Answer.Stays, Answer.Reset, static s => s.App.State.Freeze.HeldByUser,
            static s => Freeze( s, held: false ), static s => Freeze( s, held: true ),
            "Whether the user holds the freeze. A question refuses to change it. The practice board ends it, as a new page does." ) { Place = Place.Method },
        new( nameof( AppState.PreviousBoard ), Answer.GivenBack, Answer.GivenBack, static s => s.App.State.PreviousBoard,
            static s => Choose( s, CommandNames.ToggleBlackboard, ( ) => s.App.State.PreviousBoard = BoardId.Blackboard ),
            static s => s.App.State.PreviousBoard = new BoardId( "another" ) ),
        new( nameof( AppState.Session ), Answer.GivenBack, Answer.GivenBack, static s => s.Session.Document, Draw, SelectInk ) { Place = Place.Method }
    ];

    private static Row[] OverlayRows =>
    [
        new( nameof( AppState.ChromeMode ), Answer.GivenBack, Answer.Stays, static s => s.App.State.ChromeMode, static s => Focus( s, on: false ),
            static s => Focus( s, on: true ), "Entering a mode ends the practice board, and the mode goes on." ) { EndsPractice = true },
        new( nameof( AppState.Drawing ), Answer.GivenBack, Answer.Stays, static s => s.App.State.Drawing.Requested,
            static s => DrawInPassthrough( s, on: false ), static s => DrawInPassthrough( s, on: true ),
            "Passthrough ends the practice board, and goes on. A question puts it back." ) { EndsPractice = true, OnlyBeforeQuestion = true },
        new( nameof( AppState.StrokeHalo ), Answer.Stays, Answer.Stays, static s => s.App.State.StrokeHalo, static s => Halo( s, StrokeHalo.Off ),
            static s => Halo( s, StrokeHalo.Auto ), OverlayChoice ),
        new( nameof( AppState.StatusVisible ), Answer.Stays, Answer.Stays, static s => s.App.State.StatusVisible,
            static s => ShowStatusBar( s, shown: false ), static s => ShowStatusBar( s, shown: true ), OverlayChoice ),
        new( nameof( AppState.FloatingBadgeVisible ), Answer.Stays, Answer.Stays, static s => s.App.State.FloatingBadgeVisible,
            static s => ShowFloatingBadge( s, shown: false ), static s => ShowFloatingBadge( s, shown: true ), OverlayChoice ),
        new( nameof( AppState.ZoomPillVisible ), Answer.Stays, Answer.Stays, static s => s.App.State.ZoomPillVisible,
            static s => ShowZoomPill( s, shown: false ), static s => ShowZoomPill( s, shown: true ), OverlayChoice ),
        new( nameof( AppState.ColorProfile ), Answer.Stays, Answer.Stays, static s => s.App.State.ColorProfile, ChoosePrintProfile,
            ChooseHighContrastProfile, OverlayChoice ),
        new( nameof( AppState.RenderProfileId ), Answer.Stays, Answer.Stays, static s => s.App.State.RenderProfileId, ChoosePrintProfile,
            ChooseHighContrastProfile, OverlayChoice ),
        new( nameof( AppState.Toolbar ), Answer.Stays, Answer.Stays, static s => s.App.State.Toolbar.Layout,
            static s => LayOutToolbar( s, CommandNames.ToolbarLayoutSimple, ToolbarLayout.Simple ),
            static s => LayOutToolbar( s, CommandNames.ToolbarLayoutAdvanced, ToolbarLayout.Advanced ), OverlayChoice ),
        new( nameof( AppState.StatusBarOptions ), Answer.Stays, Answer.Stays, static s => s.App.State.StatusBarOptions.ZoomPillOnlyWhenZoomed,
            static s => s.App.State.StatusBarOptions = s.App.State.StatusBarOptions with { ZoomPillOnlyWhenZoomed = false },
            static s => s.App.State.StatusBarOptions = s.App.State.StatusBarOptions with { ZoomPillOnlyWhenZoomed = true }, OverlayChoice ),
        new( nameof( AppState.InputHudOptions ), Answer.Stays, Answer.Stays, static s => s.App.State.InputHudOptions.Position,
            static s => PlaceInputHud( s, InputHudPosition.TopLeft ),
            static s => Choose( s, CommandNames.CycleInputHudPosition, ( ) => PlaceInputHud( s, InputHudPosition.TopRight ) ), OverlayChoice )
    ];

    private static Row[] ElsewhereRows =>
    [
        new( nameof( InteractionRuntime.Repeat ), Answer.GivenBack, Answer.Stays, static s => Runtime( s ).Repeat?.Name,
            static s => ActOnInk( s, CommandNames.NudgeSelectionRight ), static s => ActOnInk( s, CommandNames.DuplicateSelected ),
            $"{NotDecided} - after the practice board, Repeat runs an action that was made on it" ) { Place = Place.Elsewhere },
        new( nameof( PresentationState.Mode ), Answer.GivenBack, Answer.Stays, static s => s.App.PresentationMode,
            static s => Point( s, CommandNames.ToggleSpotlight, PresentationMode.Spotlight ),
            static s => Point( s, CommandNames.ToggleLaserPointer, PresentationMode.Laser ),
            $"{NotDecided} - the practice board keeps the pointer. A question clears it for its marks and puts it back." ) { Place = Place.Elsewhere },
        new( nameof( PresentationState.Clicks ), Answer.GivenBack, Answer.Stays, static s => Presentation( s ).Clicks,
            static s => ShowClicks( s, shown: false ), static s => ShowClicks( s, shown: true ), SavedSwitch ) { Place = Place.Elsewhere },
        new( nameof( InputHud ), Answer.GivenBack, Answer.Stays, static s => Runtime( s ).InputHud.On, static s => ShowInputHud( s, shown: false ),
            static s => ShowInputHud( s, shown: true ), SavedSwitch ) { Place = Place.Elsewhere },
        new( nameof( StyleLibraryState.ChosenPreset ), Answer.Stays, Answer.GivenBack, static s => s.App.State.StyleLibrary.ChosenPreset,
            ForgetPreset, ChoosePreset, PresetChoice ) { Place = Place.Elsewhere },
        new( nameof( StyleLibraryState.BeforePreset ), Answer.Stays, Answer.GivenBack, static s => s.App.State.StyleLibrary.BeforePreset,
            ForgetPreset, ChoosePreset, PresetChoice ) { Place = Place.Elsewhere },
        new( nameof( StyleLibraryState.ChosenPalette ), Answer.Stays, Answer.Stays, static s => s.App.State.StyleLibrary.ChosenPalette,
            static s => s.App.State.StyleLibrary.ChoosePalette( 0 ),
            static s => Choose( s, CommandNames.ChoosePalette, ( ) => s.App.State.StyleLibrary.ChoosePalette( 1 ) ),
            "Which colours the toolbar offers, whatever drawing is on the overlay." ) { Place = Place.Elsewhere },
        new( nameof( Session.CanvasAnchor ), Answer.GivenBack, Answer.GivenBack, static s => s.App.CanvasAnchor,
            static s => AnchorCanvas( s, new( 100, 200 ) ), static s => AnchorCanvas( s, new( 300, 400 ) ),
            $"{NotDecided} - it comes back with the session, but only a question starts with a copy of it" ) { Place = Place.Elsewhere }
    ];

    private static Row[] NotEditingRows =>
    [
        Row.NotEditing( nameof( AppState.Config ), "The settings, which are the same for every drawing." ),
        Row.NotEditing( nameof( AppState.ProfileViews ), "The colour profiles that the settings list." ),
        Row.NotEditing( nameof( AppState.ProductVersion ), "A fact about the program." ),
        Row.NotEditing( nameof( AppState.Outputs ), "The monitors as the host reports them." ),
        Row.NotEditing( nameof( AppState.KeyboardFocusedSince ), "The keyboard focus as the host reports it." ),
        Row.NotEditing( nameof( AppState.Presses ), "A count of input." ),
        Row.NotEditing( nameof( AppState.DrawnAt ), "The time of the last drawing input." ),
        Row.NotEditing( nameof( AppState.TextExitGuard ), "A short wait after typed text ends." ),
        Row.NotEditing( nameof( AppState.UnfinishedRecording ), "Whether a crash left a recording on disk." ),
        Row.NotEditing( nameof( AppState.Replay ), "The frame a running replay shows, which stops when another drawing is shown." ),
        Row.NotEditing( nameof( AppState.BoardDraft ), "The draft of the open board editor, which closes when the drawing is set aside." ),
        Row.NotEditing( nameof( AppState.PalettePreview ), PreviewOnly ),
        Row.NotEditing( nameof( AppState.PreviewTools ), PreviewOnly ),
        Row.NotEditing( nameof( AppState.PreviewNoteColor ), PreviewOnly ),
        Row.NotEditing( nameof( AppState.PreviewSlot ), PreviewOnly, Place.Method ),
        Row.NotEditing( nameof( AppState.RecordingStage ), "A recording runs beside the drawing and never changes it.", Place.Method ),
        Row.NotEditing( nameof( AppState.StatusSelection ), "The status line's text for the selection, kept to save work.", Place.Method ),
        Row.NotEditing( nameof( AppState.Operations ), "The work under way in the background and its history.", Place.Method ),
        Row.NotEditing( nameof( AppState.Notices ), "The notices, which go by themselves.", Place.Method ),
        Row.NotEditing( nameof( AppState.Surfaces ), "The chrome and the open panels, which keep their own state.", Place.Method ),
        Row.NotEditing( nameof( StyleLibraryState.Presets ), SavedLibrary, Place.Elsewhere ),
        Row.NotEditing( nameof( StyleLibraryState.PresetSlots ), SavedLibrary, Place.Elsewhere ),
        Row.NotEditing( nameof( StyleLibraryState.Palettes ), SavedLibrary, Place.Elsewhere ),
        Row.NotEditing( nameof( StyleLibraryState.PresetToasts ), "A saved preference, whether choosing a preset shows a notice.", Place.Elsewhere ),
        Row.NotEditing( nameof( StyleLibraryState.Revision ), "A count of changes to the library.", Place.Elsewhere )
    ];

    private static void Magnify( Scenario s, string command, int steps )
    {
        var state = s.App.State;

        Choose( s, command, ( ) => state.SpotlightMagnification = SpotlightValues.StepMagnification( state.SpotlightMagnification, steps ) );
    }

    /// <summary>The pen gets its colour on the live desktop, and a board with a pen of its own then keeps that colour for later.</summary>
    private static void TakePenToABoard( Scenario s, string colorCommand, Rgba color )
    {
        Choose( s, CommandNames.ReturnToTransparent, static ( ) => { } );
        s.Command( colorCommand );
        Choose( s, CommandNames.ToggleBlackboard, ( ) => s.App.State.PenBeforeBoards = color );
    }

    private static void SelectInk( Scenario s )
    {
        s.Command( CommandNames.EnterPenMode );
        Draw( s );
        s.Command( CommandNames.EnterSelectMode );
        s.Command( CommandNames.SelectAllObjects );
    }

    private static void ActOnInk( Scenario s, string command )
    {
        SelectInk( s );
        s.Command( command );
    }

    private static object ReadView( Scenario s )
    {
        var view = s.App.State.Viewport;

        return (view.Zoom, view.Pan, view.Frozen?.Asset);
    }

    private static void Zoom( Scenario s, bool zoomed )
    {
        var view = s.App.State.Viewport;
        if ( zoomed )
        {
            Choose( s, CommandNames.ZoomIn, ( ) => Runtime( s ).ChangeView( view.ZoomAt( 2, new( 300, 200 ) ) ) );
        }
        else if ( view.Zoom > 1 )
        {
            Choose( s, CommandNames.ResetZoom, ( ) => Runtime( s ).ChangeView( view.Reset( ) ) );
        }
    }

    private static void Freeze( Scenario s, bool held )
    {
        var freeze = s.App.State.Freeze;
        Action direct = held ? ( ) => freeze.Hold( oneMonitor: false ) : freeze.EndUserHold;
        if ( s.App.State.Backdrop.IsLive )
        {
            Switch( s, CommandNames.ToggleFreeze, freeze.HeldByUser, held, direct );

            return;
        }

        // The practice board covers the desktop, so the command has nothing to freeze.
        direct( );
    }

    private static void Focus( Scenario s, bool on )
    {
        var state = s.App.State;
        var mode = on ? ChromeMode.Focus : ChromeMode.None;

        Switch( s, CommandNames.ToggleFocusMode, state.ChromeMode == ChromeMode.Focus, on, ( ) => state.ChromeMode = mode );
    }

    private static void DrawInPassthrough( Scenario s, bool on )
    {
        var drawing = s.App.State.Drawing.Requested == DrawRequest.Sticky;

        Switch( s, CommandNames.PassthroughDrawToggle, drawing, on, ( ) => Runtime( s ).Passthrough.ToggleDrawing( null ) );
    }

    private static void Halo( Scenario s, StrokeHalo halo )
    {
        var state = s.App.State;

        Switch( s, CommandNames.ToggleStrokeHalo, state.StrokeHalo != StrokeHalo.Off, halo != StrokeHalo.Off, ( ) => state.StrokeHalo = halo );
    }

    private static void ShowStatusBar( Scenario s, bool shown )
    {
        var state = s.App.State;

        Switch( s, CommandNames.ToggleStatusBar, state.StatusVisible, shown, ( ) => state.StatusVisible = shown );
    }

    private static void ShowFloatingBadge( Scenario s, bool shown )
    {
        var state = s.App.State;

        Switch( s, CommandNames.ToggleFloatingBadge, state.FloatingBadgeVisible, shown, ( ) => state.FloatingBadgeVisible = shown );
    }

    private static void ShowZoomPill( Scenario s, bool shown )
    {
        var state = s.App.State;

        Switch( s, CommandNames.ToggleZoomChip, state.ZoomPillVisible, shown, ( ) => state.ZoomPillVisible = shown );
    }

    private static void ChoosePrintProfile( Scenario s ) =>
        Choose( s, CommandNames.ColorProfilePrint, ( ) => s.App.State.ColorProfile = ColorProfile.Print );

    private static void ChooseHighContrastProfile( Scenario s ) =>
        Choose( s, CommandNames.ColorProfileHighContrast, ( ) => s.App.State.ColorProfile = ColorProfile.HighContrast );

    private static void LayOutToolbar( Scenario s, string command, ToolbarLayout layout )
    {
        var state = s.App.State;

        Choose( s, command, ( ) => state.Toolbar = state.Toolbar with { Layout = layout } );
    }

    private static void PlaceInputHud( Scenario s, InputHudPosition position )
    {
        var state = s.App.State;

        state.InputHudOptions = state.InputHudOptions with { Position = position };
    }

    private static PresentationState Presentation( Scenario s ) => Runtime( s ).Canvas.Presentation;

    private static void Point( Scenario s, string command, PresentationMode mode ) => Choose( s, command, ( ) => Presentation( s ).Toggle( mode ) );

    private static void ShowClicks( Scenario s, bool shown )
    {
        var presentation = Presentation( s );

        Switch( s, CommandNames.ToggleClickHighlights, presentation.Clicks, shown, ( ) => presentation.SetClicks( shown ) );
    }

    private static void ShowInputHud( Scenario s, bool shown )
    {
        var hud = Runtime( s ).InputHud;

        Switch( s, CommandNames.ToggleInputHud, hud.On, shown, ( ) => hud.On = shown );
    }

    /// <summary>A changed style forgets the preset, except the style of a question's marks.</summary>
    private static void ForgetPreset( Scenario s )
    {
        var library = s.App.State.StyleLibrary;
        var chosen = library.ChosenPreset;
        s.Command( CommandNames.SetColorBlue );
        if ( QuestionIsOpen( s ) )
        {
            Assert.Equal( chosen, library.ChosenPreset );
            library.ForgetPreset( );
        }
    }

    private static void ChoosePreset( Scenario s )
    {
        var library = s.App.State.StyleLibrary;
        var preset = library.Presets[0].Id;

        Choose( s, CommandNames.ChooseStylePreset, ( ) => library.ChoosePreset( preset, s.Session.Tools ), preset );
    }

    private static void AnchorCanvas( Scenario s, Point2 origin )
    {
        // Only a session that is not anchored takes an anchor.
        s.App.State.Publish( s.Session with { CanvasAnchor = null } );
        s.App.AnchorCanvas( origin );
    }
}
