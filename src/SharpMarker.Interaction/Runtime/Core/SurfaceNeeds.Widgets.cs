using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Runtime.Core;

internal interface IWidgetCommandCatalog
{
    CommandCatalog Commands { get; }
}

/// <summary>The commands a widget can activate, rebind or forward, and closing its surface.</summary>
internal interface IWidgetCommands : IWidgetCommandCatalog
{
    Outcome ActivateToolbar( string command, Rect2? anchor = null );

    Outcome EditShortcut( string command );

    Outcome? HandleForwardedShortcut( KeyEvent key );

    void Close( SurfaceId id );

    void Tell( string message );
}

/// <summary>The style edits made by a widget's slider or colour field.</summary>
internal interface IWidgetStyleEdits
{
    StyleEditSession? BeginStyleEdit( string? property = null );

    Outcome StepHighlightRadius( int steps );

    Outcome PreviewColor( Rgba color );

    Outcome ApplyFill( Rgba color );

    Outcome RecolorSwatch( int index, Rect2 anchor );

    Outcome SetPenSmoothing( int value );

    Outcome SetShapeDetection( int value );
}

internal interface IPropertiesStyleEdits
{
    StyleEditSession? BeginPropertiesEdit( );

    Outcome ActivatePropertyChoice( string command );
}

internal interface IToolbarConfiguration
{
    ToolbarConfig Toolbar { get; }
}

/// <summary>A widget grip's movement and restoring the position on cancellation.</summary>
internal interface IWidgetMovement : IToolbarConfiguration
{
    void RestoreToolbarPosition( ToolbarConfig config );

    Outcome MoveToolbar( Vector2 delta, Rect2 bounds );
}

/// <summary>Only the widget engine's input, editing and layout needs.</summary>
internal interface IWidgetSurfaceContext : IInteractionText, IInteractionClock, IViewportRead, IWidgetCommands, IWidgetStyleEdits, IWidgetMovement
{
}

/// <summary>A command row's availability and checked state.</summary>
internal interface IWidgetCommandQueries : IWidgetCommandCatalog
{
    Availability Availability( string name );

    bool IsChecked( string name );
}

internal interface IWidgetPalette
{
    System.Collections.Immutable.ImmutableArray<ColorPalette> Palettes { get; }

    int ChosenPalette { get; }
}

/// <summary>What the Properties panel's row builder reads.</summary>
internal interface IPropertyRowsContext : IInteractionText, ISessionRead, IShapeGeometry, IWidgetCommandQueries, IWidgetPalette
{
    Scene Scene { get; }

    EraserMode EraserMode { get; }

    Rgba NextNoteColor { get; }
}

/// <summary>What the toolbar's style controls read, also when built inside a popup.</summary>
internal interface IToolbarStylesContext : IPropertyRowsContext
{
    System.Collections.Immutable.ImmutableArray<ShapeId> Selection { get; }

    Shape? PrimaryShape { get; }

    Shape? TypedShape { get; }

    ToolSettings? PreviewTools { get; }

    PresentationMode PresentationMode { get; }

    ToolbarConfig ShownToolbar { get; }

    bool StickyNoteArmed { get; }

    SharpMarker.Domain.Kinds.EraserShape EraserShape { get; }

    string FontFamily { get; }

    Shape? FillShape( );

    string? HardToSeeOn( Rgba ink );

    bool CanMagnifySpotlight { get; }

    float SpotlightMagnification { get; }

    float ClickRadius { get; }

    AppConfig Config { get; }

    bool PenFeelOpen { get; }
}

/// <summary>The toolbar's size edit, without access to the rest of the popup's context.</summary>
internal interface IToolbarSizeEditContext : IToolbarConfiguration
{
    void PreviewToolbarSize( float scale );

    Outcome KeepToolbarSize( );
}
