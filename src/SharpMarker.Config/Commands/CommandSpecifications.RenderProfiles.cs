using System.Collections.Immutable;

namespace SharpMarker.Config;

public static partial class CommandSpecifications
{
    private static ImmutableArray<CommandSpecification> RenderProfileCommands( ) =>
    [
        new( new( CommandIds.PresentRenderProfileNext ), CommandNames.RenderProfileNext, "Next colour profile", CommandGroups.Present,
            "render colour color profile cycle next", [], CommandVisibility.Menu | CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.PresentRenderProfilePrevious ), CommandNames.RenderProfilePrevious, "Previous colour profile", CommandGroups.Present,
            "render colour color profile cycle previous", [], CommandVisibility.Menu | CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.PresentRenderProfileOff ), CommandNames.RenderProfileOff, "Colour profile off", CommandGroups.Present,
            "render colour color profile normal off", [], CommandVisibility.Menu | CommandVisibility.Palette | CommandVisibility.Help )
    ];
}
