using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

public abstract partial class PresetsText
{
    internal string Problem( PresetIssue issue, DocumentText documents ) => issue.Kind switch
    {
        PresetProblem.NoPalette => NoPalette,
        PresetProblem.NoPreset => NoPreset,
        PresetProblem.NeedsName => NeedsName,
        PresetProblem.NeedsColor => NeedsColor,
        PresetProblem.NoControls => NoControls,
        PresetProblem.TooLong => TooLong( StyleLibraryLimits.MaximumNameLength ),
        PresetProblem.TooManyColors => TooManyColors( StyleLibraryLimits.MaximumColors ),
        PresetProblem.Taken => Taken( issue.Name ?? "" ),
        PresetProblem.InvalidLibrary => LibraryProblem( issue.LibraryProblem!, documents ),
        _ => throw new ArgumentOutOfRangeException( nameof( issue ) )
    };

    internal string Describe( PresetIssue issue, DocumentText documents )
    {
        var problem = Problem( issue, documents );

        return issue.Target switch
        {
            PresetIssueTarget.Palette => PaletteIssue( issue.Index + 1, problem ),
            PresetIssueTarget.Preset => PresetIssue( issue.Index + 1, problem ),
            PresetIssueTarget.Slot => SlotIssue( issue.Index + 1, problem ),
            _ => problem
        };
    }

    private static string LibraryProblem( StyleLibraryProblem problem, DocumentText documents ) =>
        documents.ValidationProblem( problem.Kind, problem.ExpectedSlots );
}
