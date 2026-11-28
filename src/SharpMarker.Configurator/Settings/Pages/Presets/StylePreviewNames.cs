using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal enum StylePreviewBackground
{
    Both,
    Whiteboard,
    Blackboard
}

internal static class StylePreviewNames
{
    internal const string Drawing = "drawing";

    internal const string Key = "preview";

    internal const string Card = "drawing_preview";

    internal const string Help = "drawing_preview_help";

    internal const string StripSuffix = "preview";

    internal const double SlotWidth = 160;

    internal const double SlotHeight = 64;

    internal const double PresetWidth = 96;

    internal const double PresetHeight = 38;

    internal static string Image( StylePreviewBoard board ) => Card + "_" + board;

    internal static string Warning( StylePreviewBoard board ) => Image( board ) + ColorControlNames.WarningSuffix;

    internal static string Segment( StylePreviewBackground background ) => Card + "_background_" + background;
}
