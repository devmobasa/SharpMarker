using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// Which commands the palette lists: Choose pages separately on each monitor only while drawing spans several monitors, Open log folder
/// only when the host keeps a log folder, and every other command always.
/// </summary>
internal static class PaletteListing
{
    internal static bool Lists( string command, IPaletteRows palette ) => command switch
    {
        PaletteCommandNames.PagePerMonitor => palette.IsOn( PaletteCommandNames.UseSeveralMonitors ),
        CommandNames.OpenLogFolder => palette.HasLogFolder,
        _ => true
    };
}
