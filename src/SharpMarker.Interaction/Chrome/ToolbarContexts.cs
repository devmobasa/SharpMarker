using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

/// <summary>What the toolbar's style controls read, also when built inside a popup.</summary>
internal interface IToolbarStylesContext : IPropertyRowsContext, IWidgetCommandCatalog
{
    ImmutableArray<ShapeId> Selection { get; }

    Shape? PrimaryShape { get; }

    Shape? TypedShape { get; }

    ToolSettings? PreviewTools { get; }

    PresentationMode PresentationMode { get; }

    ToolbarConfig ShownToolbar { get; }

    bool StickyNoteArmed { get; }

    EraserShape EraserShape { get; }

    string FontFamily { get; }

    Shape? FillShape( );

    string? HardToSeeOn( Rgba ink );

    bool CanMagnifySpotlight { get; }

    float SpotlightMagnification { get; }

    float ClickRadius { get; }

    AppConfig Config { get; }

    bool PenFeelOpen { get; }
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
