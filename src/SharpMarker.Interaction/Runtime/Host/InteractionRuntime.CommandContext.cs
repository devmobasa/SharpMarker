using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal HostCapabilities HostCapabilities { get; } = new( );

    /// <summary>An availability check never runs the command, so its context carries no closure over how it would run.</summary>
    private static readonly Func<CommandDef, object?, Outcome> NotRun = static ( _, _ ) => Outcome.Ignored;

    private CommandContext Context( CommandDef command, Modifiers mods, Point2? anchor, object? value = null, bool fromKey = false ) =>
        Context( command, value, ( definition, argument ) => CanvasCommands.Run( definition, argument, mods, anchor, fromKey ), UiText );

    private CommandContext Context( CommandDef command, object? value, Func<CommandDef, object?, Outcome> execute, UiText text )
    {
        var fontChange = Styles.RequiresTextStyleAdmission( command.Name, value );

        return new CommandContext( State.Session, State.Selection, execute )
        {
            UiText = text,
            Kinds = State.Kinds,
            HasLastPage = PaletteHistory.HasRecentPage,
            Recording = State.Recording,
            UnfinishedRecording = State.UnfinishedRecording,
            Zoom = State.Viewport.Zoom,
            MultiMonitor = State.Config.Overlay.MultiMonitor,
            OutputCount = State.OutputCount,
            ConnectedOutputCount = State.ConnectedOutputCount,
            ViewCount = State.ViewCount,
            OutputMoveSupported = State.OutputMoveSupported,
            OutputMoveBusy = IsOutputMoveBusy( ),
            Frozen = State.Viewport.Frozen is not null || State.Freeze.HeldByUser,
            BoardMoved = State.Viewport.Offset != default,
            ToolbarEnabled = State.Config.Toolbar.Enabled,
            ChromeHidden = State.ChromeHidden,
            ChromeTakesToolbar = State.ChromeTakesToolbar,
            ToolLocked = State.PresenterToolLocked,
            CaptureEnabled = State.Config.Capture.Enabled,
            CaptureUnavailable = HostCapabilities.CaptureRefusal( command.Name ) is { } refusal ? text.Workers.Messages[refusal] : null,
            BoardLimit = State.Config.Boards.MaxCount,
            AutoCreateBoards = State.Config.Boards.AutoCreate,
            SaveEnabled = State.Config.Session.Save,
            TextInput = Typing,
            ComposingText = Text.Active?.Composing == true,
            Review = State.Surfaces.Contains( new( SurfaceNames.Review ) ),
            Gesture = Canvas.HasGesture || Styles.Active is not null || ImageCrop is not null,
            PointerGesture = Canvas.HasPointerGesture,
            ButtonsHeld = Router.ButtonsHeld,
            Cropping = ImageCrop is not null,
            FreeformDraft = Canvas.HasFreeformDraft,
            PresetSelected = State.StyleLibrary.ChosenPreset is not null || value is ToolPreset,
            Value = value,
            Busy = command.Operation is { } operation && State.Operations.IsBlocked( operation.Slot ) ||
                       (fontChange || command.Name is CommandNames.ToggleQuickHelp or CommandNames.DuplicateBoard or CommandNames.PeekBoards) &&
                       (State.Operations.IsHeld( OperationHold.Document | OperationHold.Overlay ) || State.Surfaces.HasModalPanel( )) ||
                       command.Name is CommandNames.ToggleQuickHelp or CommandNames.DuplicateBoard && State.Surfaces.Contains( BoardPeekSurface.SurfaceId ) ||
                       command.Name is CommandNames.ToggleQuickHelp or CommandNames.DuplicateBoard or CommandNames.PeekBoards &&
                       State.Surfaces.Contains( BoardEditorSurface.SurfaceId ),
            RepeatAvailable = Repeat is not null,
            FontChange = fontChange,
            PendingEdits = State.Operations.IsBusy( OperationSlot.ShapeClipboard ) ||
                               State.Operations.IsBusy( OperationSlot.Import ) ||
                               State.Operations.IsBusy( OperationSlot.RedactionFreeze )
        };
    }
}
