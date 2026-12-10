using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// What the command palette, Help and the other command panels read and do: the commands they list and run, the rows and previews
/// <see cref="PaletteSource"/> builds, the edits <see cref="PaletteCommands"/> makes, the shortcuts they change and the area they are placed in.
/// </summary>
internal sealed class PaletteContext( InteractionRuntime owner ) : ICommandPanelContext
{
    public bool HasLogFolder => owner.HostCapabilities.LogFolder is not null;

    public TouchConfig TouchSettings => owner.State.Config.Touch;

    public bool TouchRelevant => TouchSettings.Gestures == true || owner.TouchInput.HasTouched;

    public bool PanButtonsVisible => owner.State.Surfaces.Find<Chrome.ZoomPillSurface>( )?.PanControlsShown == true;

    public bool IncludesNewMonitors => owner.State.Config.Overlay.UseSeveralMonitors && owner.State.Config.Overlay.Monitors.IncludeNew;

    public UiText UiText => owner.UiText;

    public InteractionClock Clock => owner.State.Clock;

    public Size2 Size => owner.State.Viewport.Size;

    public ITextLayoutEngine TextLayout => owner.State.ShapeContext.TextLayout;

    public Session Session => owner.State.Session;

    public Scene Scene => owner.State.Scene;

    public int SelectionCount => owner.State.Selection.Length;

    public DrawingConfig DrawingConfig => owner.State.Config.Drawing;

    public Rect2 FreeArea => owner.ChromeLayout.FreeArea;

    /// <summary>The free area for presentation chrome, clear of the toolbar where it is drawn while dodging.</summary>
    public Rect2 FloatingFreeArea => owner.ChromeLayout.FloatingFreeArea;

    public Rect2? DrawnToolbarBounds => owner.ChromeLayout.DrawnToolbarBounds;

    public PresentationConfig HelpStyle => owner.State.Config.Overlay;

    /// <summary>Chrome animations snap to where they end, as <c>ui.reducedMotion</c> asks.</summary>
    public bool MotionReduced => owner.State.Config.Ui.MotionReduced;

    public bool AnimatePalette => owner.State.Config.Overlay.AnimatePalette && !MotionReduced;

    /// <summary>How the palette lands.</summary>
    public PaletteLandingStyle PaletteLandingStyle => owner.State.Config.Overlay.PaletteLanding;

    public float PaletteScale => owner.State.Config.Overlay.PaletteScale;

    public int PaletteRows => owner.State.Config.Overlay.PaletteRows;

    public CommandCatalog Commands => owner.Commands;

    public IReadOnlyList<CommandId> Recent => owner.PaletteHistory.Recent;

    public IEnumerable<SceneId> RecentPages => owner.PaletteHistory.RecentPages;

    /// <summary>What the rows show besides their own input, which the context menu's rows show too.</summary>
    public PanelVisualState VisualState => owner.Panels.VisualState;

    public Availability Availability( string name, object? value = null ) => owner.Availability( name, value, UiText );

    public Outcome Execute( string name, Point2? anchor = null, bool fromPalette = false, object? value = null ) =>
        owner.Execute( name, value, anchor: anchor, fromPalette: fromPalette, slow: true );

    public bool IsChecked( string command ) => owner.Panels.IsChecked( command );

    public bool IsOn( string command ) => owner.Panels.IsOn( command );

    public string RowLabel( CommandDef command ) => owner.Panels.RowLabel( command );

    /// <summary>A command's key used where a panel took it itself, which the tips count as the key being known.</summary>
    public void KeyUsed( string name ) => owner.Onboarding.Used( owner.Commands.Get( name ), slow: false );

    public void Close( SurfaceId id ) => owner.State.Surfaces.Remove( id );

    public Outcome OpenPaletteSearching( string query ) => owner.Chrome.OpenPaletteSearching( query );

    /// <summary>The command palette's key, or null when it has none.</summary>
    public string? PaletteKey => owner.Onboarding.Key( CommandNames.OpenCommandPalette );

    /// <summary>Asks, over the palette, for a new shortcut for a command.</summary>
    public Outcome EditShortcut( CommandDef command ) =>
        ScreenQuestion.RefuseCommand( owner ) ?? owner.Chrome.EditShortcut( command );

    public Outcome ClearShortcut( CommandDef command ) =>
        ScreenQuestion.RefuseCommand( owner ) ?? owner.ClearShortcut( command );

    public Outcome ResetShortcut( CommandDef command ) =>
        ScreenQuestion.RefuseCommand( owner ) ?? owner.ResetShortcut( command );

    public PaletteSources PaletteSources => owner.PaletteSource.Sources;

    public Availability SessionAvailability => owner.PaletteSource.SessionAvailability;

    public ImmutableArray<PaletteResult> PaletteResults( ) => owner.Publisher.Question is null ? owner.PaletteSource.Results( ) : [];

    public Availability PaletteAvailability( string command, object? value = null ) => owner.PaletteSource.RowAvailability( command, value );

    public PalettePreview? PreparePreview( PaletteResult row ) => owner.PaletteSource.PreparePreview( row );

    public string? LiveValue( string command, ImmutableArray<PaletteResult> results ) => owner.PaletteSource.LiveValue( command, results );

    public void PreviewPalette( PalettePreview? preview ) => owner.PaletteCommands.Preview( preview );

    public Outcome ShowPaletteSetting( ConfiguratorFieldTarget field ) =>
        ScreenQuestion.RefuseCommand( owner ) ?? owner.PaletteCommands.ShowSetting( field );

    public Outcome SearchSettings( string query, string? section ) =>
        ScreenQuestion.RefuseCommand( owner ) ?? owner.Chrome.OpenConfigurator( section, search: query );

    public Outcome ResizePalette( float scale ) =>
        ScreenQuestion.RefuseCommand( owner ) ?? owner.PaletteCommands.Resize( scale );
}
