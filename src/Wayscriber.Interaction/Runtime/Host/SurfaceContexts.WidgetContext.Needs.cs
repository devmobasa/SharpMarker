using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Chrome;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Replay;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Widgets;

namespace Wayscriber.Interaction.Runtime.Host;

public sealed partial class WidgetContext
{
    UiText IInteractionText.UiText => UiText;

    bool IToolbarPopupControls.ToolbarShows( string command ) => ToolbarShows( command );

    void IToolbarPopupControls.NoteToolbarPane( string pane ) => NoteToolbarPane( pane );

    bool IToolbarPopupControls.TimerRunning => TimerRunning;

    ReplayPlayer? IToolbarPopupControls.Replay => Replay;

    Tool? IToolbarDisplay.DragHintTool => DragHintTool;

    bool IToolbarDisplay.HoldHintsShown => HoldHintsShown;

    bool IToolbarDisplay.ChromeHidesToolbar => ChromeHidesToolbar;

    bool IToolbarDisplay.ChromeShrinksToolbar => ChromeShrinksToolbar;

    bool IToolbarPopupControls.ToolLocked => ToolLocked;

    (EraserMode Mode, Wayscriber.Domain.Kinds.EraserShape Shape) IToolbarMenus.Eraser => Eraser;

    bool IWidgetCommands.HasCommand( string name ) => Commands.All.Any( command => command.Name == name );

    Outcome? IWidgetCommands.HandleForwardedShortcut( KeyEvent key ) => HandleForwardedShortcut( key );

    IPropertyEdit? IWidgetStyleEdits.BeginStyleEdit( string? property ) => BeginStyleEdit( property );

    Shape? IToolbarStylesContext.FillShape( ) => FillShape( );

    string? IToolbarStylesContext.HardToSeeOn( Rgba ink ) => HardToSeeOn( ink );

    float IToolbarStylesContext.ClickRadius => _owner.Canvas.Presentation.ClickRadius;

    IPropertyEdit? IPropertiesStyleEdits.BeginPropertiesEdit( ) => _owner.Styles.BeginStyleEdit( PropertiesTarget );

    Outcome IPropertiesStyleEdits.ActivatePropertyChoice( string command ) => _owner.ToolbarCommands.ActivateToolbar( command, styleTarget: PropertiesTarget );

    private StyleTarget PropertiesTarget => (Selection.IsEmpty, _owner.Text.Active is not null) switch
    {
        (false, _ ) => StyleTarget.Selection,
        (true, true ) => StyleTarget.TypedText,
        _ => StyleTarget.Defaults
    };

    long IToolbarDisplay.DrawnAt => DrawnAt;

    Point2? IToolbarDisplay.Pointer => Pointer;

    bool IToolbarDisplay.ToolbarMenuOpen => ToolbarMenuOpen;

    Outcome IWidgetCommands.EditShortcut( string command ) => EditShortcut( command );

    Outcome IWidgetStyleEdits.SetPenSmoothing( int value ) => SetPenSmoothing( value );

    Outcome IWidgetStyleEdits.SetShapeDetection( int value ) => SetShapeDetection( value );

    Outcome IWidgetStyleEdits.StepHighlightRadius( int steps ) => _owner.StyleView.StepHighlightRadius( steps ) ?? Outcome.Consumed;

    Outcome IToolbarPopupControls.SetReplayPace( int milliseconds ) => SetReplayPace( milliseconds );

    Outcome IToolbarMenus.OpenChromeMenu( string pane, Rect2 anchor ) => OpenChromeMenu( pane, anchor );

    Outcome IToolbarPopupControls.ChromeMenuAction( string command ) => ChromeMenuAction( command );

    void IToolbarSizeEditContext.PreviewToolbarSize( float scale ) => PreviewToolbarSize( scale );

    Outcome IToolbarSizeEditContext.KeepToolbarSize( ) => KeepToolbarSize( );

    Outcome IToolbarContext.ResizeToolbar( float scale ) => ResizeToolbar( scale );
}
