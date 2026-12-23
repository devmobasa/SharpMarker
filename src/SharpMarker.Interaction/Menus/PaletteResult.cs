using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Menus;

internal enum PaletteKind
{
    Commands, Stamps, Selection, Boards, Pages, Presets, Colours, Sessions, Fonts, Profiles, Templates, Layouts, Themes, StatusPositions, ZoomPositions,
    HudPositions, Landings, Languages, TextWeights, DrawingAreas
}

/// <summary>A cached search result; its value travels through the normal command dispatcher only on confirmation.</summary>
internal sealed record PaletteResult( PaletteKind Kind, string Label, string Command, object? Value = null )
{
    internal string Aliases { get; init; } = "";

    internal string SearchText { get; init; } = "";

    internal bool Current { get; init; }

    /// <summary>The label as the row shows it, such as a page under its board's name; searches and exact names still go by the label.</summary>
    internal string? Shown { get; init; }

    /// <summary>What the row says at its end in place of its group's name, such as the board and place of a page.</summary>
    internal string? Detail { get; init; }

    internal Availability Availability { get; init; } = Availability.Yes;

    internal SceneThumbnailVisual? Thumbnail { get; init; }

    internal bool More { get; init; }

    /// <summary>The command that does exactly what this result does, such as Colour: Red for the first quick colour; null for none.</summary>
    internal string? SameAs { get; init; }

    internal LabelDecoration? Decoration { get; init; }
}

internal sealed record CurrentPaletteSession;

internal readonly record struct PaletteSources(
    FontCatalog? Fonts,
    ImmutableArray<ToolPreset> Presets,
    ImmutableArray<ColorPalette> Palettes,
    ImmutableArray<PresetSlot?> Slots,
    PaletteSessions Sessions,
    Availability SessionAvailability );

/// <summary>
/// The sessions the palette lists: the current one's name and the recent ones. A save changes only the time it was saved, which the palette
/// does not show, so an autosave does not rebuild the results under a live preview.
/// </summary>
internal readonly record struct PaletteSessions( string Name, ImmutableArray<RecentSessionItem> Recent )
{
    internal static PaletteSessions Of( SessionPanelInfo info ) => new( info.Name, info.Recent.IsDefault ? [] : info.Recent );

    public bool Equals( PaletteSessions other ) => Name == other.Name && (Recent == other.Recent || Recent.SequenceEqual( other.Recent ));

    public override int GetHashCode( ) => HashCode.Combine( Name, Recent.Length );
}
