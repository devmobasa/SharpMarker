using SharpMarker.Interaction.Presentation;
namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// What the command panel's and the context menu's rows show besides their own input: the session, selection, chrome and toolbar
/// revisions, and what the revisions do not count. The zoom is compared rather than the view revision, which counts every pan, and whether a
/// preset is chosen rather than the tools revision, which counts every move of a swatch's colour picker.
/// </summary>
internal readonly record struct PanelVisualState(
    long Session,
    long Selection,
    long Chrome,
    long Toolbar,
    PresentationMode Presentation,
    float Zoom,
    bool Typing,
    bool Preview,
    bool Busy,
    bool Preset,
    DateTimeOffset? SavedAt,
    PaletteUpdateInfo? Update );
