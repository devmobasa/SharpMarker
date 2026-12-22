using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The toolbar's visibility, pointer and activity, read by its retained motion and layout.</summary>
internal interface IToolbarDisplay
{
    bool ChromeHidesToolbar { get; }

    bool ChromeShrinksToolbar { get; }

    bool HoldHintsShown { get; }

    long DrawnAt { get; }

    Point2? Pointer { get; }

    bool ToolbarMenuOpen { get; }

    Tool? DragHintTool { get; }

    bool OperationBusy { get; }

    bool HasGesture { get; }

    bool MotionReduced { get; }
}

/// <summary>The toolbar and popup's menus, preset slots and eraser readout.</summary>
internal interface IToolbarMenus
{
    Outcome OpenChromeMenu( string pane, Rect2 anchor );

    Outcome OpenToolbarMenu( string pane, Rect2 anchor );

    ImmutableArray<PresetSlot?> PresetSlots { get; }

    (EraserMode Mode, EraserShape Shape) Eraser { get; }
}

internal interface IToolbarContext : IWidgetSurfaceContext, IToolbarStylesContext, IToolbarDisplay, IToolbarMenus, IStateRevisions
{
    Rgba? PreviewNoteColor { get; }

    (Style Style, TextStyle TextStyle)? TypedControls { get; }

    Outcome ResizeToolbar( float scale );

    Outcome OpenPenFeel( Rect2? anchor );
}

/// <summary>The popup's chrome menus, playback controls and saved style choices.</summary>
internal interface IToolbarPopupControls
{
    Outcome ChromeMenuAction( string command );

    Outcome Execute( string command, Point2? anchor = null );

    Outcome Execute( string command, object value );

    Rect2 FreeArea { get; }

    InputHudPosition InputHudPosition { get; }

    void NoteToolbarPane( string pane );

    Outcome OpenCanvasMenuPane( string pane );

    bool PresetToasts { get; }

    ImmutableArray<ToolPreset> Presets { get; }

    Guid? ChosenPreset { get; }

    ReplayPlayer? Replay { get; }

    Outcome SetReplayPace( int milliseconds );

    PresentationConfig StatusBarOptions { get; }

    bool TimerRunning { get; }

    bool ToolLocked { get; }

    Outcome ToolbarPreference( string command );

    bool ToolbarShows( string command );
}

internal interface IToolbarPopupContext : IWidgetSurfaceContext, IToolbarStylesContext, IToolbarMenus, IToolbarSizeEditContext, IToolbarPopupControls
{
}

internal interface IPropertiesContext : IWidgetSurfaceContext, IPropertyRowsContext, ISceneIndex, IStateRevisions, IPropertiesStyleEdits
{
    ImmutableArray<ShapeId> Selection { get; }

    bool HasPreview { get; }

    Rect2 FreeArea { get; }

    Outcome OpenPropertyColor( string property, Rect2? anchor = null );

    Outcome Execute( string command, Point2? anchor = null );
}

internal interface IBoardEditorWidgetsContext : IWidgetSurfaceContext, ISessionRead
{
    Rect2 FreeArea { get; }
}

/// <summary>The board editor's draft, its publication and the picker and name prompt it owns.</summary>
internal interface IBoardEditorContext : IInteractionText
{
    void Show( Board draft );

    void Closed( );

    Outcome Keep( Board draft );

    Outcome PickColor( Rgba color, Rect2 anchor, Action<Rgba> chosen, Action canceled );

    bool IsOpen( ISurface editor );

    Outcome Name( string present, Action<string> named );

    void Close( SurfaceId id );
}
