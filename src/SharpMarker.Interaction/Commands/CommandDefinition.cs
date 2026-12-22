using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

public enum RefusalReason
{
    None, NoSelection, SelectToolRequired, NeedTwoObjects, AlreadyGrouped, NoGroup, NeedText, Locked, NoUndo, NoRedo,
    NoRepeat, NoPreset, NotZoomed, NotTransparent, ToolbarDisabled, CaptureDisabled, SaveDisabled, Busy, TextInput,
    ReviewOpen, SceneLimit, FirstScene, LastScene, LastSceneDeletion, NoDeletedScene, InvalidValue, MaxZoom,
    BoardNotMoved, NothingToExport, ChromeHidden, BoardLimit, NoDeletedBoard, FirstBoard, LastBoard, NoBoard, ToolLocked
}

public readonly record struct Availability( RefusalReason Reason, string? Text = null )
{
    public bool Available => Reason == RefusalReason.None;

    public static Availability Yes => new( RefusalReason.None );
}

/// <summary>
/// What a command is checked and run against. It is a value, so an availability check, which the toolbar, menus, palette rows and panels
/// make once per control each time they are built, puts nothing on the heap.
/// </summary>
public readonly record struct CommandContext( Session Session, ImmutableArray<ShapeId> Selection, Func<CommandDef, object?, Outcome> Execute )
{
    public required UiText UiText { get; init; }

    private static readonly ShapeKindRegistry BuiltInKinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );

    public ShapeKindRegistry Kinds { get; init; } = BuiltInKinds;

    /// <summary>What the command acts on when it acts on one of several things, such as the board a menu row names.</summary>
    public object? Value { get; init; }

    public Scene Scene => Session.Document.Active;

    /// <summary>What the current page shows behind its drawings.</summary>
    public Backdrop Backdrop => Session.Document.BackdropOf( Scene );

    /// <summary>There is a page to go back to.</summary>
    public bool HasLastPage { get; init; }

    /// <summary>Where a screen recording has got to.</summary>
    public RecordingPhase Recording { get; init; }

    /// <summary>A crash left a recording.</summary>
    public bool UnfinishedRecording { get; init; }

    public float Zoom { get; init; } = 1;

    /// <summary>A whiteboard or blackboard scene was moved from where it started.</summary>
    public bool BoardMoved { get; init; }

    public bool ToolbarEnabled { get; init; } = true;

    /// <summary>A chrome mode hides the chrome, so the tour and quick help, which need it, wait.</summary>
    public bool ChromeHidden { get; init; }

    /// <summary>A chrome mode hides or shrinks the toolbar; a toolbar key then leaves it, even with the toolbar disabled.</summary>
    public bool ChromeTakesToolbar { get; init; }

    /// <summary>Presenter mode keeps the locked Laser: commands that choose another tool are refused while it lasts.</summary>
    public bool ToolLocked { get; init; }

    public bool CaptureEnabled { get; init; } = true;

    /// <summary>Why the host cannot run this command, most often because it cannot capture, as its refusal reads, or null when it can.</summary>
    internal string? CaptureUnavailable { get; init; }

    /// <summary>The most live boards a session holds, as configured.</summary>
    public int BoardLimit { get; init; } = BoardEdits.DefaultLimit;

    /// <summary>A board slot key past the last board makes boards up to it, as <c>boards.autoCreate</c> asks, within the board limit.</summary>
    public bool AutoCreateBoards { get; init; }

    public bool SaveEnabled { get; init; } = true;

    public bool Cropping { get; init; }

    public bool FreeformDraft { get; init; }

    public bool TextInput { get; init; }

    public bool ComposingText { get; init; }

    public bool Gesture { get; init; }

    /// <summary>A held canvas pointer gesture (drawing, erasing, moving or panning), excluding style previews and drafts.</summary>
    public bool PointerGesture { get; init; }

    /// <summary>A pointer button is down anywhere: on the canvas, or over a surface such as the toolbar's grip being dragged.</summary>
    public bool ButtonsHeld { get; init; }

    public bool Review { get; init; }

    public bool Busy { get; init; }

    public bool PresetSelected { get; init; }

    public bool RepeatAvailable { get; init; }

    /// <summary>A family choice, including picker opening, repeat and a preset that changes or restores the future-text family.</summary>
    public bool FontChange { get; init; }

    /// <summary>A paste, an image import or a redaction is on its way into the document.</summary>
    public bool PendingEdits { get; init; }

    public bool MultiMonitor { get; init; } = true;

    public int OutputCount { get; init; }

    public int ConnectedOutputCount { get; init; }

    /// <summary>How many monitors the overlay covers at once.</summary>
    public int ViewCount { get; init; } = 1;

    public bool OutputMoveSupported { get; init; } = true;

    public bool OutputMoveBusy { get; init; }

    public bool Frozen { get; init; }
}

/// <summary>
/// A command as one catalogue offers it. <see cref="Specification"/> says what the command is, where it shows and what it allows; the
/// catalogue adds its text in the selected language, the label and Help keys the drag settings give it, and the operation it starts.
/// </summary>
public sealed record CommandDef( CommandSpecification Specification )
{
    /// <summary>The stable id configuration files keep.</summary>
    public CommandId Id => Specification.Id;

    /// <summary>The name dispatch, the daemon and Wayscriber-compatible bindings use.</summary>
    public string Name => Specification.Name;

    public string Label { get; init; } = Specification.Label;

    public string Category { get; init; } = Specification.Category;

    public string Keywords { get; init; } = Specification.Keywords;

    public string Description { get; init; } = Specification.Description;

    /// <summary>What Help shows as the command's keys instead of its bindings; the middle button's drag settings may change it.</summary>
    public string? HelpBindingOverride { get; init; } = Specification.HelpBindingOverride;

    public string EnglishSearchText { get; init; } = "";

    public string HelpSearchText { get; init; } = "";

    /// <summary>A two-state command's labels for what it does next, in the selected language; none for other commands.</summary>
    public ToggleLabels? Toggle { get; init; } = Specification.Toggle;

    /// <summary>The operation this command starts, or null. Dispatch and availability read it instead of the command name.</summary>
    public OperationCommand? Operation { get; init; }

    /// <summary>The label for a toggle found on or off: what running it does next. Other commands keep their label.</summary>
    public string StateLabel( bool on ) => Toggle is { } labels ? labels.For( on ) : Label;

    public Availability CanRun( CommandContext context ) => CommandAvailability.For( this, context );

    public Outcome Run( CommandContext context, object? value = null ) => context.Execute( this, value );
}
