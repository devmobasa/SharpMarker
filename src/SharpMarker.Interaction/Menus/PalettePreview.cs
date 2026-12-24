using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

/// <summary>Cached, reversible display overrides owned by one open palette. None are persistence snapshots.</summary>
internal sealed record PalettePreview
{
    internal (string Id, PropertyValue Value)? TextProperty { get; init; }

    internal ScenePreview? Overlay { get; init; }

    internal Scene? Scene { get; init; }

    internal ToolSettings? Tools { get; init; }

    internal UiTheme? Theme { get; init; }

    internal string? Profile { get; init; }

    internal ToolbarConfig? Toolbar { get; init; }

    internal PresentationConfig? Status { get; init; }

    internal InputHudConfig? Hud { get; init; }
}
