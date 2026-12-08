using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Menus;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The palette's rows besides the commands, what they preview and show, its own edits, and the recent commands and pages.</summary>
internal interface IPaletteRows
{
    bool HasLogFolder { get; }

    PaletteSources PaletteSources { get; }

    Availability SessionAvailability { get; }

    ImmutableArray<PaletteResult> PaletteResults( );

    Availability PaletteAvailability( string command, object? value = null );

    PalettePreview? PreparePreview( PaletteResult row );

    string? LiveValue( string command, ImmutableArray<PaletteResult> results );

    void PreviewPalette( PalettePreview? preview );

    Outcome ShowPaletteSetting( ConfiguratorFieldTarget field );

    Outcome SearchSettings( string query, string? section );

    Outcome ResizePalette( float scale );

    /// <summary>Whether a toggle is on now, so that running it turns it off.</summary>
    bool IsOn( string command );

    IReadOnlyList<CommandId> Recent { get; }

    IEnumerable<SceneId> RecentPages { get; }

    Outcome OpenPaletteSearching( string query );
}

/// <summary>How the palette and Help look and move: their style, size, rows and landing, and reduced motion.</summary>
internal interface IPaletteLook
{
    PresentationConfig HelpStyle { get; }

    /// <summary>Chrome animations snap to where they end, as <c>ui.reducedMotion</c> asks.</summary>
    bool MotionReduced { get; }

    bool AnimatePalette { get; }

    /// <summary>How the palette lands.</summary>
    PaletteLandingStyle PaletteLandingStyle { get; }

    float PaletteScale { get; }

    int PaletteRows { get; }

    DrawingConfig DrawingConfig { get; }
}

/// <summary>The shortcuts the palette changes, its own key, and a key the palette took itself, which the tips count as known.</summary>
internal interface IPaletteShortcuts
{
    /// <summary>Asks, over the palette, for a new shortcut for a command.</summary>
    Outcome EditShortcut( CommandDef command );

    Outcome ClearShortcut( CommandDef command );

    Outcome ResetShortcut( CommandDef command );

    /// <summary>The command palette's key, or null when it has none.</summary>
    string? PaletteKey { get; }

    /// <summary>A command's key used where a panel took it itself, which the tips count as the key being known.</summary>
    void KeyUsed( string name );
}
