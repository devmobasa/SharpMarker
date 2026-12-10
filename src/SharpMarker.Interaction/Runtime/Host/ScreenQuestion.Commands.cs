using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    private static readonly FrozenSet<string> MarkCommands = new[]
    {
        CommandNames.AdjustFontSizeScroll,
        CommandNames.AdjustThicknessScroll,
        CommandNames.IncreaseThickness,
        CommandNames.DecreaseThickness,
        CommandNames.IncreaseFontSize,
        CommandNames.DecreaseFontSize,
        CommandNames.IncreaseMarkerOpacity,
        CommandNames.DecreaseMarkerOpacity,
        CommandNames.SetColorRed,
        CommandNames.SetColorGreen,
        CommandNames.SetColorBlue,
        CommandNames.SetColorYellow,
        CommandNames.SetColorOrange,
        CommandNames.SetColorPink,
        CommandNames.SetColorPurple,
        CommandNames.SetColorWhite,
        CommandNames.SetColorBlack,
        CommandNames.ToggleFill,
        CommandNames.NoteColorBlue,
        CommandNames.NoteColorGreen,
        CommandNames.NoteColorOrange,
        CommandNames.NoteColorPink,
        CommandNames.NoteColorPurple,
        CommandNames.NoteColorYellow,
        CommandNames.CycleStampGlyph,
        CommandNames.ToggleCheckbox,
        CommandNames.ToggleTextBold,
        CommandNames.ToggleTextItalic,
        CommandNames.ToggleTextHalo,
        CommandNames.SetTextWeight,
        CommandNames.EraserModeObject,
        CommandNames.EraserModePixel,
        CommandNames.ToggleEraserMode,
        CommandNames.EraserShapeRound,
        CommandNames.EraserShapeRectangle,
        CommandNames.RedactionBlackout,
        CommandNames.RedactionBlur,
        CommandNames.RedactionEllipse,
        CommandNames.RedactionPixelate,
        CommandNames.RedactionRectangle,
        CommandNames.RedactionSecure,
        CommandNames.CycleBlurStyle,
        CommandNames.ArrowHeadsBoth,
        CommandNames.ArrowHeadsEnd,
        CommandNames.ArrowHeadsStart,
        CommandNames.ArrowStyleCurved,
        CommandNames.ArrowStylePointy,
        CommandNames.ArrowStyleStandard,
        CommandNames.CycleArrowStyle,
        CommandNames.ToggleNumberedArrows,
        CommandNames.ClearArrowLabel,
        CommandNames.RestartArrowLabels,
        CommandNames.RestartCalloutNumbers,
        CommandNames.ClearCanvas,
        CommandNames.SelectAllObjects,
        CommandNames.SelectNextObject,
        CommandNames.SelectPreviousObject,
        CommandNames.DeleteSelected,
        CommandNames.DuplicateSelected,
        CommandNames.EditSelectionText,
        CommandNames.OpenSelectionProperties,
        CommandNames.OpenCommandPalette,
        CommandNames.QuestionMarkNote,
        CommandNames.QuestionSetMarkNumber,
        CommandNames.QuestionMakeMarkFirst,
        CommandNames.QuestionRemoveMarkNumber,
        CommandNames.QuestionNumberThisMark,
        CommandNames.GroupSelection,
        CommandNames.UngroupSelection,
        CommandNames.LockSelection,
        CommandNames.UnlockSelection,
        CommandNames.BringSelectionToFront,
        CommandNames.BringSelectionForward,
        CommandNames.SendSelectionBackward,
        CommandNames.SendSelectionToBack,
        CommandNames.RotateSelectionClockwise,
        CommandNames.RotateSelectionCounterclockwise,
        CommandNames.ResetSelectionRotation,
        CommandNames.SetSelectionRotation,
        CommandNames.MoveSelectionToStart,
        CommandNames.MoveSelectionToEnd,
        CommandNames.MoveSelectionToTop,
        CommandNames.MoveSelectionToBottom,
        CommandNames.Undo,
        CommandNames.Redo,
        CommandNames.UndoAll,
        CommandNames.RedoAll,
        CommandNames.CustomUndo,
        CommandNames.CustomRedo
    }.ToFrozenSet( StringComparer.Ordinal );

    private static bool Allows( CommandDef command ) =>
        command.Specification.CategoryId == CommandCategoryId.Tools && command.Name != CommandNames.ClearSavedToolState ||
        MarkCommands.Contains( command.Name ) || CanvasCommands.IsStyleValue( command.Name ) || CanvasCommands.IsNudge( command.Name );

    internal static Availability? CommandRestriction( InteractionRuntime owner, CommandDef command, UiText text )
    {
        var question = owner.Publisher.Question;
        if ( command.Name == CommandNames.QuestionMarkNote && question?.CanTargetMark != true )
        {
            return new( RefusalReason.NoSelection, text.Capture.MarkNoteNeedsMark );
        }

        if ( IsNumberCommand( command.Name ) && NumberingRestriction( question, command.Name, text ) is { } refusal )
        {
            return refusal;
        }

        return question is not null && !Allows( command ) ? new( RefusalReason.Busy, text.Capture.QuestionFinishFirst ) : null;
    }

    private static Availability? NumberingRestriction( ScreenQuestion? question, string command, UiText text )
    {
        if ( question?.CanNumberSelection != true )
        {
            return new( RefusalReason.NoSelection, text.Capture.MarkNumberNeedsSelection );
        }

        if ( command == CommandNames.QuestionNumberThisMark )
        {
            return question.SelectedMarkIsUnnumbered ? null : new( RefusalReason.InvalidValue, text.Capture.MarkAlreadyNumbered );
        }

        return question.SelectedMarkIsUnnumbered ? new( RefusalReason.InvalidValue, text.Capture.MarkNeedsNumber ) : null;
    }

    private static bool IsNumberCommand( string name ) => name is CommandNames.QuestionSetMarkNumber or CommandNames.QuestionMakeMarkFirst
        or CommandNames.QuestionRemoveMarkNumber or CommandNames.QuestionNumberThisMark;

    /// <param name="name">A catalogue command, or null for a direct settings action outside the drawing commands.</param>
    internal static Outcome? RefuseCommand( InteractionRuntime owner, string? name = null ) =>
        owner.Publisher.Question is not null && (name is null || !Allows( owner.Commands.Get( name ) )) ? RefuseChange( owner ) : null;

    internal static Outcome RefuseChange( InteractionRuntime owner )
    {
        var reason = new CommandRefusalNotice( static text => text.Capture.QuestionFinishFirst );
        owner.State.Notices.Tell( reason.Format( owner.UiText ) );

        return Outcome.Refused( reason );
    }
}
