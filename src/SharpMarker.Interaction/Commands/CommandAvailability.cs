using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal static partial class CommandAvailability
{
    public static Availability For( CommandDef command, CommandContext context )
    {
        var name = command.Name;
        if ( Output( name, context ) is { } output )
        {
            return output;
        }

        if ( PresetSlotCommands.TryParse( name, out _ ) && context.Gesture )
        {
            return new( RefusalReason.Busy, BusyText( context ) );
        }

        if ( Presentation( command, context ) is { } presentation )
        {
            return presentation;
        }

        if ( context.ToolLocked && ChoosesTool( command ) )
        {
            return new( RefusalReason.ToolLocked, context.UiText.Refusals.PresenterModeKeepsTheLaser );
        }

        if ( context.Review && name != CommandNames.Exit )
        {
            return new( RefusalReason.ReviewOpen, context.UiText.Refusals.CloseReviewFirst );
        }

        if ( TextFormattingRefusal( command, context ) is { } typing )
        {
            return typing;
        }

        if ( CropBlocked( command, context ) )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.FinishOrCancelTheCrop );
        }

        if ( CanvasBusy( command, context ) )
        {
            return new( RefusalReason.Busy, BusyText( context ) );
        }

        if ( IsEraserChoice( name ) && context.PointerGesture )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.FinishThePointerInteractionBeforeChangingTheEraser );
        }

        if ( command.Specification.NeedsToolbar &&
             !context.ToolbarEnabled &&
             !(context.ChromeTakesToolbar && name is CommandNames.ToggleToolbar or CommandNames.CycleToolbarDisplay or CommandNames.FocusToolbar) )
        {
            return new( RefusalReason.ToolbarDisabled, context.UiText.Refusals.EnableTheToolbarInSettingsFirst );
        }

        if ( name == CommandNames.SaveSession && !context.SaveEnabled )
        {
            return new( RefusalReason.SaveDisabled, context.UiText.Refusals.SessionSavingIsDisabled );
        }

        if ( !context.CaptureEnabled && Gate( command ) is { } gate )
        {
            return new( RefusalReason.CaptureDisabled, gate switch
            {
                CaptureGate.Screenshot => context.UiText.Refusals.CaptureIsDisabledInConfig,
                CaptureGate.MarkdownExport => context.UiText.CommandPanel.MarkdownExport[MarkdownExportTextKey.Disabled],
                CaptureGate.PdfExport => context.UiText.Refusals.PDFExportIsDisabledInConfig,
                CaptureGate.SvgExport => context.UiText.Refusals.SVGExportIsDisabledInConfig,
                _ => context.UiText.Refusals.PNGExportIsDisabledInConfig
            } );
        }

        if ( context.CaptureUnavailable is { } unavailable )
        {
            return new( RefusalReason.CaptureDisabled, unavailable );
        }

        return View( name, context ) ?? RecordingRefusal( name, context ) ?? HistoryAndSelection( command, context );
    }

    private static Availability? TextFormattingRefusal( CommandDef command, CommandContext context )
    {
        if ( context.ComposingText && (TextFormattingCommands.IsCommand( command.Name ) || command.Name == CommandNames.ToggleCheckbox) )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.FinishComposingTextFirst );
        }

        if ( context.TextInput && !command.Specification.AllowDuringTextInput )
        {
            return new( RefusalReason.TextInput, context.UiText.Refusals.FinishTypingFirst );
        }

        return null;
    }

    private static Availability? Presentation( CommandDef command, CommandContext context )
    {
        if ( !command.Specification.NeedsSettledInput )
        {
            return null;
        }

        if ( command.Name == CommandNames.ToggleQuickHelp && context.ChromeHidden )
        {
            return new( RefusalReason.ChromeHidden, context.UiText.Refusals.QuickHelpNeedsVisibleChrome );
        }

        if ( context is { ComposingText: true } or { Gesture: true } or { ButtonsHeld: true } or { Busy: true } )
        {
            return new( RefusalReason.Busy, BusyText( context ) );
        }

        return null;
    }

    /// <summary>
    /// A command that chooses the tool: a tool, the radial menu that offers them, the tool reset, holding or switching the eraser, or a preset
    /// slot, which brings its own tool. Presenter mode's lock leaves presentation pointer commands available.
    /// </summary>
    private static bool ChoosesTool( CommandDef command )
    {
        if ( command.Specification.CategoryId == CommandCategoryId.Tools )
        {
            return true;
        }

        return command.Name is CommandNames.EraserModeObject or CommandNames.EraserModePixel or CommandNames.ToggleEraserMode ||
               command.Name.StartsWith( PresetSlotCommands.ApplyPrefix, StringComparison.Ordinal );
    }

    /// <summary>What disabling capture turns off: gated operations and the screen read by freezing, eyedropper and text recognition.</summary>
    private static CaptureGate? Gate( CommandDef command ) => command.Operation is { Gate: not CaptureGate.None } gated ? gated.Gate :
        ReadsTheScreen( command.Name ) ? CaptureGate.Screenshot : null;

    /// <summary>The commands that read the screen without an operation of their own: the eyedropper, text recognition and both freezes.</summary>
    private static bool ReadsTheScreen( string name ) => name is CommandNames.PickScreenColor or CommandNames.CopyTextFromScreen or
        CommandNames.ToggleFreeze or CommandNames.ToggleFreezeMonitor;

    private static bool CanvasBusy( CommandDef command, CommandContext context ) =>
        context is { FontChange: true } and ({ Gesture: true } or { ButtonsHeld: true } or { Busy: true }) ||
        context.Gesture && NeedsFinishedCanvas( command, context is { FreeformDraft: true } or { Cropping: true } ) ||
        context.Busy && IsPixelOperation( command );

    private static string BusyText( CommandContext context )
    {
        var text = context.UiText.Refusals;
        if ( context.ComposingText )
        {
            return text.FinishComposingTextFirst;
        }

        if ( context.Cropping )
        {
            return text.FinishCroppingWithEnterOrCancelWithEscape;
        }

        if ( context.FreeformDraft )
        {
            return text.FinishThePolygonFirst;
        }

        return context is { Gesture: true } or { ButtonsHeld: true } ? text.FinishThePointerInteractionFirst : text.FinishTheCurrentOperationFirst;
    }

    private static bool CropBlocked( CommandDef command, CommandContext context ) => context.Cropping &&
                                                                                     (command is
                                                                                     {
                                                                                         Specification.CategoryId: CommandGroups.Edit,
                                                                                         Name: not CommandNames.OpenSelectionProperties
                                                                                     } ||
                                                                                      command.Name.StartsWith( ProtocolNames.NudgeSelection,
                                                                                          StringComparison.Ordinal ));

    /// <summary>Property and pixel operations wait for the canvas; presentation's settled-input gate is checked first.</summary>
    private static bool NeedsFinishedCanvas( CommandDef command, bool freeform ) => command.Name == CommandNames.OpenSelectionProperties ||
                                                                                    command.Name == CommandNames.OpenCommandPalette && !freeform ||
                                                                                    IsPixelOperation( command );

    private static bool IsPixelOperation( CommandDef command ) => command.Operation is { NeedsFinishedCanvas: true };

    /// <summary>Commands that change the eraser's mode or brush, which wait for a press or drag under way to finish.</summary>
    private static bool IsEraserChoice( string name ) => name is CommandNames.EraserModeObject or CommandNames.EraserModePixel or CommandNames.ToggleEraserMode
        or CommandNames.EraserShapeRound or CommandNames.EraserShapeRectangle;

    private static Availability? ClipboardAvailability( string name, CommandContext context )
    {
        if ( name is CommandNames.CopyShapes or CommandNames.CutShapes or CommandNames.CopyShapesImage )
        {
            // A selection is the Select tool's, or one an Alt+click made with another tool; either can be copied.
            if ( context.Selection.IsEmpty )
            {
                return new( RefusalReason.NoSelection, context.UiText.Refusals.SelectObjectsToCopy );
            }

            if ( name == CommandNames.CutShapes && !HasUnlockedSelected( context.Scene, context.Selection ) )
            {
                return new( RefusalReason.Locked, context.UiText.Refusals.TheSelectionIsLocked );
            }
        }

        if ( name is CommandNames.CopyShapes or CommandNames.CutShapes or CommandNames.CopyShapesImage or CommandNames.CopyAsMarkdown or
             CommandNames.PasteShapes or CommandNames.PasteAsNotes &&
             (context is { Busy: true } or { Gesture: true }) )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.FinishTheCurrentOperationFirst );
        }

        return null;
    }

    /// <summary>Whether a shape of the scene is selected and unlocked; a loop, since every check of Cut asks.</summary>
    private static bool HasUnlockedSelected( Scene scene, ImmutableArray<ShapeId> selection )
    {
        foreach ( var shape in scene.Shapes )
        {
            if ( !shape.Locked && selection.Contains( shape.Id ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What stops an image command: anything but one selected image, or a locked image or group for the crops.</summary>
    private static Availability? ImageAvailability( string name, CommandContext context )
    {
        var target = context.Selection.Length == 1 ? Find( context.Scene, context.Selection[0] ) : null;
        if ( target is null ||
             !context
                 .Kinds.For( target )
                 .Capabilities.HasFlag( ShapeCapabilities.Image ) )
        {
            return new( RefusalReason.NoSelection, context.UiText.Refusals.SelectOneImage );
        }

        if ( name != CommandNames.RetryImageObject && (target.Locked || target.Group is { } group && HasLockedMember( context.Scene, group )) )
        {
            return new( RefusalReason.Locked, context.UiText.Refusals.TheImageIsLocked );
        }

        return null;
    }

    private static Shape? Find( Scene scene, ShapeId id )
    {
        foreach ( var shape in scene.Shapes )
        {
            if ( shape.Id == id )
            {
                return shape;
            }
        }

        return null;
    }

    private static bool HasLockedMember( Scene scene, GroupId group )
    {
        foreach ( var shape in scene.Shapes )
        {
            if ( shape.Locked && shape.Group == group )
            {
                return true;
            }
        }

        return false;
    }

    private static Availability HistoryAndSelection( CommandDef command, CommandContext context )
    {
        var name = command.Name;
        if ( name is CommandNames.CropImage or CommandNames.ResetImageCrop or CommandNames.RetryImageObject && ImageAvailability( name, context ) is { } image )
        {
            return image;
        }

        if ( ClipboardAvailability( name, context ) is { } clipboard )
        {
            return clipboard;
        }

        var history = context.Session.Histories[context.Scene.Id];

        // A one-way playback changes the history over seconds; an edit landing meanwhile would interleave with its steps.
        if ( IsOneWayPlayback( name ) && context.PendingEdits )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.FinishTheCurrentOperationFirst );
        }

        if ( IsUndoCommand( name ) && history.Undo.IsEmpty && !context.Gesture )
        {
            return new( RefusalReason.NoUndo,
                context.Backdrop.Picture is not null ? context.UiText.Refusals.NothingToUndoDeletePageForImage : context.UiText.Refusals.NothingToUndo );
        }

        if ( IsRedoCommand( name ) && history.Redo.IsEmpty )
        {
            return new( RefusalReason.NoRedo, context.UiText.Refusals.NothingToRedo );
        }

        if ( NeedsReplaySteps( name ) && history.Undo.IsEmpty )
        {
            return new( RefusalReason.NoUndo, context.UiText.Refusals.NothingToReplay );
        }

        if ( name == CommandNames.ClearReplayMarks && !ReplayMarks.HasAny( history ) )
        {
            return new( RefusalReason.NoUndo, context.UiText.Refusals.NoReplayMarks );
        }

        if ( NeedsSelectTool( name, context ) )
        {
            return new( RefusalReason.SelectToolRequired, context.UiText.Refusals.ChooseTheSelectToolFirst );
        }

        if ( command.Specification.NeedsSelection )
        {
            return Selection( command, context );
        }

        return Scenes( command, context );
    }

    /// <summary>
    /// Choosing objects from the keyboard is the Select tool's. Nudging needs it too, unless an Alt+click selected objects with another tool,
    /// as Wayscriber's quick select leaves them selected for every selection command.
    /// </summary>
    private static bool NeedsSelectTool( string name, CommandContext context ) =>
        context.Session.Tools.CurrentTool != Tool.Select &&
        (IsSelectToolCommand( name ) || IsNudgeCommand( name ) && context.Selection.IsEmpty);

    internal static bool IsSelectToolCommand( string name ) => name is
        CommandNames.SelectAllObjects or CommandNames.SelectNextObject or CommandNames.SelectPreviousObject;

    private static bool IsNudgeCommand( string name ) => name.StartsWith( ProtocolNames.NudgeSelection, StringComparison.Ordinal );

    /// <summary>Undo all, Redo all, Step undo and Step redo step by step, which play over seconds rather than at once.</summary>
    private static bool IsOneWayPlayback( string name ) =>
        name is CommandNames.UndoAllDelayed or CommandNames.RedoAllDelayed or CommandNames.CustomUndo or CommandNames.CustomRedo;

    private static bool IsUndoCommand( string name ) =>
        name is CommandNames.Undo or CommandNames.UndoAll or CommandNames.UndoAllDelayed or CommandNames.CustomUndo;

    private static bool IsRedoCommand( string name ) =>
        name is CommandNames.Redo or CommandNames.RedoAll or CommandNames.RedoAllDelayed or CommandNames.CustomRedo;

    /// <summary>
    /// A recording that is starting or saving takes no other start, and a new one needs capture on. Only a crash leaves something to recover or discard, and
    /// that waits while a recording runs, as its take lies in the same folder. So do the other chrome modes, whose windows would hide the way to stop it.
    /// </summary>
    private static Availability? RecordingRefusal( string name, CommandContext context )
    {
        var running = context.Recording is RecordingPhase.Starting or RecordingPhase.Recording or RecordingPhase.Finishing;
        if ( name == CommandNames.RecordScreen && context.Recording is RecordingPhase.Starting or RecordingPhase.Finishing )
        {
            return new( RefusalReason.NoUndo, context.UiText.Refusals.RecordingBusy );
        }

        if ( name == CommandNames.RecordScreen && !running && !context.CaptureEnabled )
        {
            return new( RefusalReason.CaptureDisabled, context.UiText.Refusals.CaptureIsDisabledInConfig );
        }

        if ( LeavesChromeMode( name ) && running )
        {
            return new( RefusalReason.NoUndo, context.UiText.Refusals.StopTheRecordingFirst );
        }

        if ( name is CommandNames.RecoverRecording or CommandNames.DiscardRecording && running )
        {
            return new( RefusalReason.NoUndo, context.UiText.Refusals.RecordingBusy );
        }

        if ( name is CommandNames.RecoverRecording or CommandNames.DiscardRecording && !context.UnfinishedRecording )
        {
            return new( RefusalReason.NoUndo, context.UiText.Refusals.NoUnfinishedRecording );
        }

        return null;
    }

    /// <summary>The commands that end a chrome mode or start another, which would show what a recording keeps out of its video.</summary>
    private static bool LeavesChromeMode( string name ) => name is CommandNames.TogglePassthrough
        or CommandNames.TogglePresenterMode
        or CommandNames.ToggleFocusMode
        or CommandNames.ToggleToolbar
        or CommandNames.CycleToolbarDisplay
        or CommandNames.FocusToolbar
        or CommandNames.ToggleStatusBar;

    private static bool NeedsReplaySteps( string name ) =>
        name is CommandNames.ReplayDrawing or CommandNames.ExportReplayMp4 or CommandNames.ExportReplayGif or CommandNames.MarkReplayEnd;

    /// <summary>Nothing selected refuses at once; only a selection is looked up in the scene.</summary>
    private static Availability Selection( CommandDef command, CommandContext context )
    {
        if ( context.Selection.IsEmpty )
        {
            return new( RefusalReason.NoSelection, context.UiText.Refusals.SelectAnObjectFirst );
        }

        return SelectedAvailability( command, context );
    }

    private static Availability SelectedAvailability( CommandDef command, CommandContext context )
    {
        var selected = context
            .Scene.Shapes.Where( shape => context.Selection.Contains( shape.Id ) )
            .ToArray( );

        if ( selected.Length == 0 )
        {
            return new( RefusalReason.NoSelection, context.UiText.Refusals.SelectAnObjectFirst );
        }

        if ( command.Name is not (CommandNames.UnlockSelection or CommandNames.LockSelection) &&
             !selected.Any( shape =>
                 !shape.Locked && (shape.Group is null || !context.Scene.Shapes.Any( member => member.Group == shape.Group && member.Locked )) ) )
        {
            return new( RefusalReason.Locked, context.UiText.Refusals.TheSelectionIsLocked );
        }

        var editable = selected
            .Where( shape => !shape.Locked && (shape.Group is null || !context.Scene.Shapes.Any( member => member.Group == shape.Group && member.Locked )) )
            .ToArray( );

        if ( ArrangeRefusal( command.Name, selected, context ) is { } refused )
        {
            return refused;
        }

        return command.Name switch
        {
            CommandNames.GroupSelection when editable.Any( shape => shape.Group is not null ) => new( RefusalReason.AlreadyGrouped,
                context.UiText.Refusals.TheSelectionIsAlreadyGrouped ),
            CommandNames.GroupSelection when editable.Length < 2 => new( RefusalReason.NeedTwoObjects, context.UiText.Refusals.SelectAtLeastTwoObjects ),
            CommandNames.UngroupSelection when selected.All( shape => shape.Group is null ) => new( RefusalReason.NoGroup,
                context.UiText.Refusals.SelectAGroupFirst ),
            CommandNames.EditSelectionText when selected.Length != 1 ||
                                                !context
                                                    .Kinds.For( selected[0] )
                                                    .Capabilities.HasFlag( ShapeCapabilities.Text ) => new( RefusalReason.NeedText,
                context.UiText.Refusals.SelectOneTextObject ),
            CommandNames.RepeatLastObjectAction when !context.RepeatAvailable => new( RefusalReason.NoRepeat,
                context.UiText.Refusals.ThereIsNoRepeatableObjectActionForThisSelection ),
            CommandNames.ApplyStylePreset when !context.PresetSelected => new( RefusalReason.NoPreset, context.UiText.Refusals.ChooseAStylePresetFirst ),
            _ => Availability.Yes
        };
    }
}
