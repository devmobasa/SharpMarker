using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class CanvasCommands
{
    /// <summary>
    /// Sticky note mode is the Text tool with a runtime-only arm flag. Pressing the key of the active Select, Text, Sticky note,
    /// Callout, Highlighter, Eraser or Shape Pen mode again returns to Pen; choosing it from the toolbar, a menu or the palette keeps it.
    /// Text and Sticky note switch between each other. Select and Callout clear the pointer; an explicit choice also relinquishes
    /// Presenter mode's temporary Laser, so reloads keep that choice.
    /// </summary>
    internal Outcome ChooseTool( Tool tool, bool note = false, bool toggle = false, bool temporary = false )
    {
        // Presenter mode's lock keeps the tool whatever asks for another, a command's side effect included, not only the commands it refuses.
        if ( State.PresenterToolLocked && !temporary )
        {
            State.Notices.Tell( _owner.UiText.Refusals.PresenterModeKeepsTheLaser );

            return Outcome.Consumed;
        }

        var work = InProgress.PolygonDraft | InProgress.ImageCrop | InProgress.Text | InProgress.Capture;
        var result = temporary ? Outcome.Ignored : _owner.TemporaryEraser.EndChoice( );
        result = result.Combine( _owner.EndInProgress( work, "Tool changed" ) );
        var current = State.Session.Tools.CurrentTool;
        var sameMode = current == tool && State.StickyNoteArmed == note;
        var toggles = toggle && tool is Tool.Select or Tool.Text or Tool.Callout or Tool.Highlighter or Tool.Eraser or Tool.ShapePen;
        var next = toggles && sameMode ? Tool.Pen : tool;
        State.StickyNoteMode = note && next == Tool.Text;
        if ( _owner.Passthrough.LightMode && !temporary )
        {
            // In passthrough the tool and the Laser change together, and the choice outlasts passthrough.
            _owner.Passthrough.Tools.Chose( tool: true );
        }
        else if ( next is Tool.Select or Tool.Callout )
        {
            _owner.Canvas.Presentation.ClearMode( );
            if ( !temporary )
            {
                _owner.Presenter.NotePointerChoice( );
            }
        }

        _owner.Publisher.Publish( State.Session with { Tools = State.Session.Tools with { CurrentTool = next } } );
        if ( next != Tool.Select )
        {
            _owner.Publisher.Select( [] );
        }

        return result.Combine( Outcome.Consumed );
    }

    /// <summary>Selects the eraser without toggling it off and records the runtime-only mode.</summary>
    internal Outcome ChooseEraser( EraserMode mode )
    {
        var choice = _owner.TemporaryEraser.EndChoice( );
        var result = State.Session.Tools.CurrentTool == Tool.Eraser ? Outcome.Consumed : ChooseTool( Tool.Eraser );
        State.EraserMode = mode;

        return choice.Combine( result );
    }

    /// <summary>Selects the pixel eraser with this brush: the brush only shapes what the pixel eraser takes, as in Wayscriber.</summary>
    private Outcome ChooseEraserShape( EraserShape shape )
    {
        var result = ChooseEraser( EraserMode.Pixel );
        State.EraserShape = shape;

        return result;
    }

    /// <summary>What a help-only entry runs: nothing. Declared before the table that reads it, as static fields start in order.</summary>
    private static readonly Func<CanvasCommands, CommandCall, Outcome> HelpOnly = static ( _, _ ) => Outcome.Consumed;

    /// <summary>
    /// The commands of the categories without a handler of their own: Input, Session, Tools, Share and View. The help-only entries describe
    /// physical gestures and are deliberately not executable shortcuts. The drawing and selection values take the property out of the name,
    /// and the nudges their direction, so each is a family.
    /// </summary>
    internal static CommandTable<CanvasCommands> InputHandlers { get; } = new(
    [
        (CommandNames.EraserModeObject, static ( canvas, _ ) => canvas.ChooseEraser( EraserMode.Object )),
        (CommandNames.EraserModePixel, static ( canvas, _ ) => canvas.ChooseEraser( EraserMode.Pixel )),
        (CommandNames.ToggleEraserMode, static ( canvas, _ ) => canvas.ToggleEraserMode( )),
        (CommandNames.EraserShapeRound, static ( canvas, _ ) => canvas.ChooseEraserShape( EraserShape.Round )),
        (CommandNames.EraserShapeRectangle, static ( canvas, _ ) => canvas.ChooseEraserShape( EraserShape.Rectangle )),
        (CommandNames.ClearSavedToolState, static ( canvas, _ ) => canvas.Chrome.ResetToolDefaults( )),
        (CommandNames.SelectNextObject, static ( canvas, _ ) => canvas.SelectNeighbour( 1 )),
        (CommandNames.SelectPreviousObject, static ( canvas, _ ) => canvas.SelectNeighbour( -1 )),
        (CommandNames.FindText, static ( canvas, _ ) => canvas._owner.OpenFind( )),
        (CommandNames.QuestionSetMarkNumber, static ( canvas, call ) => canvas._owner.Publisher.Question?.SetMarkNumber( call.Value ) ?? Outcome.Consumed),
        (CommandNames.QuestionMakeMarkFirst, static ( canvas, _ ) => canvas._owner.Publisher.Question?.SetMarkNumber( 1 ) ?? Outcome.Consumed),
        (CommandNames.QuestionRemoveMarkNumber, static ( canvas, _ ) => canvas._owner.Publisher.Question?.SetMarkNumbered( false ) ?? Outcome.Consumed),
        (CommandNames.QuestionNumberThisMark, static ( canvas, _ ) => canvas._owner.Publisher.Question?.SetMarkNumbered( true ) ?? Outcome.Consumed),
        (CommandNames.QuestionMarkNote, static ( canvas, _ ) => canvas._owner.Publisher.Question?.EditMarkNote( ) ?? Outcome.Consumed),
        (CommandNames.OpenCommandPalette, static ( canvas, _ ) => canvas.Chrome.TogglePanel( "palette" )),
        (CommandNames.InspectShortcut, static ( canvas, _ ) => canvas.Chrome.OpenPaletteStep( CommandNames.InspectShortcut )),
        (CommandNames.OpenSessionPanel, static ( canvas, _ ) => canvas.Chrome.TogglePanel( "sessions" )),
        (CommandNames.SaveSanitizedCopy, static ( canvas, _ ) => canvas._owner.Sessions.Request( SessionFileAction.Sanitized )),
        (CommandNames.SaveSession, static ( canvas, _ ) => canvas.SaveNow( )),

        // help only
        (CommandNames.DrawFreehand, HelpOnly),
        (CommandNames.DrawLine, HelpOnly),
        (CommandNames.DrawRectangle, HelpOnly),
        (CommandNames.DrawEllipse, HelpOnly),
        (CommandNames.DrawArrow, HelpOnly),
        (CommandNames.AdjustThicknessScroll, HelpOnly),
        (CommandNames.AdjustFontSizeScroll, HelpOnly),
        (CommandNames.AdjustZoomScroll, HelpOnly),
        (CommandNames.RadialMenuClick, HelpOnly),
        (CommandNames.MoveBoard, HelpOnly)
    ],
    new CommandFamily<CanvasCommands>( IsStyleValue, static ( canvas, call ) => canvas._owner.Styles.SetStyleValue( call.Name, call.Value ) ),
    new CommandFamily<CanvasCommands>( IsNudge, static ( canvas, call ) => canvas.EditCommand( call ) ) );

    /// <summary>A command of these categories that no row or family takes is consumed, as a help-only entry is.</summary>
    internal Outcome InputCommand( CommandCall call ) => InputHandlers.Run( this, call ) ?? Outcome.Consumed;

    internal static bool IsStyleValue( string name ) =>
        name.StartsWith( ProtocolNames.SetDrawing, StringComparison.Ordinal ) || name.StartsWith( ProtocolNames.SetSelection, StringComparison.Ordinal );

    internal static bool IsNudge( string name ) => name.StartsWith( ProtocolNames.NudgeSelection, StringComparison.Ordinal );

    /// <summary>
    /// Saves the session as it is drawn: a redaction still waiting for a frozen desktop goes on the page as Secure first, so the file has it.
    /// The automatic save does not come this way and leaves it waiting.
    /// </summary>
    private Outcome SaveNow( )
    {
        // before the snapshot, which has only what is on the page
        var kept = _owner.Redactions.Fail( deliberate: true );

        return kept.Combine( Outcome.With( new SaveSession( _owner.PersistenceSnapshot ) ) );
    }

    private Outcome ToggleEraserMode( ) => ChooseEraser( State.EraserMode == EraserMode.Pixel ? EraserMode.Object : EraserMode.Pixel );

    /// <summary>Selects the object after the primary one, or before it, round the end; with none selected, the first or the last.</summary>
    private Outcome SelectNeighbour( int step )
    {
        var shapes = State.Scene.Shapes;
        if ( !shapes.IsEmpty )
        {
            var index = Array.FindIndex( shapes.ToArray( ), shape => shape.Id == State.Primary );
            var next = index < 0
                ? (step > 0 ? 0 : shapes.Length - 1)
                : (index + step + shapes.Length) % shapes.Length;

            _owner.Publisher.Select( [shapes[next].Id], shapes[next].Id );
        }

        return Outcome.Consumed;
    }

    /// <summary>An arranging command, after a gesture; declared before the table that reads it.</summary>
    private static readonly Func<CanvasCommands, CommandCall, Outcome> Organized =
        AfterGesture( static ( canvas, call ) => canvas.Organize( call.Name, call.Value, call.Mods ) );

    /// <summary>
    /// The Edit commands. Image crops, replay marks, slow replays and history run as they are; every other one first ends a canvas gesture
    /// in progress. The arranging commands share <see cref="Organize"/>; Set rotation has no handler of its own there and is refused as an
    /// invalid value.
    /// </summary>
    internal static CommandTable<CanvasCommands> EditHandlers { get; } = new(
    [
        (CommandNames.ToggleCheckbox, AfterGesture( static ( canvas, _ ) => CheckboxCommands.Toggle( canvas._owner ) )),
        (CommandNames.CropImage, static ( canvas, call ) => canvas._owner.ImageCommand( call.Name )),
        (CommandNames.ResetImageCrop, static ( canvas, call ) => canvas._owner.ImageCommand( call.Name )),
        (CommandNames.MarkReplayStart, static ( canvas, call ) => canvas._owner.Playback.MarkReplay( call.Name )),
        (CommandNames.MarkReplayEnd, static ( canvas, call ) => canvas._owner.Playback.MarkReplay( call.Name )),
        (CommandNames.ClearReplayMarks, static ( canvas, call ) => canvas._owner.Playback.MarkReplay( call.Name )),
        (PlaybackController.ReplayCommand, static ( canvas, call ) => canvas._owner.Playback.Begin( call.Name )),
        (PlaybackController.UndoAllSlowly, static ( canvas, call ) => canvas._owner.Playback.Begin( call.Name )),
        (PlaybackController.RedoAllSlowly, static ( canvas, call ) => canvas._owner.Playback.Begin( call.Name )),
        (CommandNames.CustomUndo, static ( canvas, call ) => canvas._owner.Playback.Begin( call.Name )),
        (CommandNames.CustomRedo, static ( canvas, call ) => canvas._owner.Playback.Begin( call.Name )),
        (CommandNames.Undo, static ( canvas, call ) => canvas.HistoryCommand( call.Name )),
        (CommandNames.Redo, static ( canvas, call ) => canvas.HistoryCommand( call.Name )),
        (CommandNames.UndoAll, static ( canvas, call ) => canvas.HistoryCommand( call.Name )),
        (CommandNames.RedoAll, static ( canvas, call ) => canvas.HistoryCommand( call.Name )),

        // after a gesture
        (CommandNames.RotateSelectionClockwise, AfterGesture( static ( canvas, call ) => canvas.RotateSelection( call.Name ) )),
        (CommandNames.RotateSelectionCounterclockwise, AfterGesture( static ( canvas, call ) => canvas.RotateSelection( call.Name ) )),
        (CommandNames.ResetSelectionRotation, AfterGesture( static ( canvas, call ) => canvas.RotateSelection( call.Name ) )),
        (CommandNames.ClearCanvas, AfterGesture( static ( canvas, _ ) => canvas.ClearCanvas( ) )),
        (CommandNames.SelectAllObjects, AfterGesture( static ( canvas, _ ) => canvas.SelectAll( ) )),
        (CommandNames.OpenSelectionProperties, AfterGesture( static ( canvas, _ ) => canvas.ContextKey( ) )),
        (CommandNames.EditSelectionText, AfterGesture( static ( canvas, _ ) => canvas.EditSelectionText( ) )),
        (CommandNames.RepeatLastObjectAction, AfterGesture( static ( canvas, call ) => canvas.RepeatOrOrganize( call ) )),

        // arranging
        (CommandNames.DeleteSelected, Organized),
        (CommandNames.DuplicateSelected, Organized),
        (CommandNames.GroupSelection, Organized),
        (CommandNames.UngroupSelection, Organized),
        (CommandNames.LockSelection, Organized),
        (CommandNames.UnlockSelection, Organized),
        (CommandNames.BringSelectionForward, Organized),
        (CommandNames.SendSelectionBackward, Organized),
        (CommandNames.BringSelectionToFront, Organized),
        (CommandNames.SendSelectionToBack, Organized),
        (CommandNames.AlignLeft, Organized),
        (CommandNames.AlignCenter, Organized),
        (CommandNames.AlignRight, Organized),
        (CommandNames.AlignTop, Organized),
        (CommandNames.AlignMiddle, Organized),
        (CommandNames.AlignBottom, Organized),
        (CommandNames.DistributeHorizontally, Organized),
        (CommandNames.DistributeVertically, Organized),
        (CommandNames.MoveSelectionToStart, Organized),
        (CommandNames.MoveSelectionToEnd, Organized),
        (CommandNames.MoveSelectionToTop, Organized),
        (CommandNames.MoveSelectionToBottom, Organized),
        (CommandNames.SetSelectionRotation, Organized)
    ] );

    /// <summary>An Edit command that no row takes, such as a nudge the Input handler passes on, ends a gesture and is organized.</summary>
    internal Outcome EditCommand( CommandCall call ) => EditHandlers.Run( this, call ) ?? Organized( this, call );

    private static Func<CanvasCommands, CommandCall, Outcome> AfterGesture( Func<CanvasCommands, CommandCall, Outcome> run ) =>
        ( canvas, call ) =>
        {
            canvas.EndGesture( );

            return run( canvas, call );
        };

    private void EndGesture( )
    {
        if ( _owner.Canvas.HasGesture )
        {
            Router.CancelCapture( "Edit command during gesture" );
        }
    }

    private Outcome ClearCanvas( )
    {
        _owner.Canvas.Presentation.ClearInk( );
        Router.CancelCapture( "Clear drawings" );
        var result = SceneEdits.Clear( State.Scene );
        if ( result.Refusal == EditRefusal.AllLocked )
        {
            State.Notices.Tell( _owner.UiText.CanvasNotices.AllDrawingsAreLockedOrInALockedGroup );

            return Outcome.Consumed;
        }

        var cleared = State.Scene.Shapes.Length - (result.Success ? result.Value.Shapes.Length : State.Scene.Shapes.Length);
        var outcome = _owner.Publisher.Apply( result, "Clear drawings", out var published );
        if ( published )
        {
            _owner.Results.Cleared( cleared );
        }

        return outcome;
    }

    private Outcome SelectAll( )
    {
        _owner.Publisher.Select( State.Scene.Shapes.Select( shape => shape.Id ) );

        return Outcome.Consumed;
    }

    private Outcome EditSelectionText( )
    {
        var shape = State.Scene.Shapes.First( shape => shape.Id == State.Primary );
        if ( !State
                .Kinds.For( shape )
                .Capabilities.HasFlag( ShapeCapabilities.Text ) )
        {
            State.Notices.Tell( _owner.UiText.CanvasNotices.SelectOneTextObject );

            return Outcome.Consumed;
        }

        return _owner.Text.BeginText( shape.Placement.Origin, shape );
    }

    private Outcome RepeatOrOrganize( CommandCall call )
    {
        if ( _owner.Repeat is { } repeat )
        {
            return RepeatLastAction( repeat );
        }

        return Organize( call.Name, call.Value, call.Mods );
    }

    /// <summary>Replays drawing history; a background change also ends the current freeze.</summary>
    /// <remarks>Internal playback steps also settle touch before reading the session or publishing a history result.</remarks>
    internal Outcome HistoryCommand( string name )
    {
        var touch = _owner.TouchInput.EndForViewCommand( );

        if ( _owner.Styles.Active is not null )
        {
            _owner.Styles.Active.Cancel( );

            return touch
                .Combine( Router.CancelCapture( "History during style preview" ) )
                .Combine( Outcome.Consumed );
        }

        if ( _owner.Canvas.HasGesture || Router.ButtonsHeld )
        {
            _owner.Canvas.CancelPolygonDraft( );

            return touch
                .Combine( Router.CancelCapture( "History during gesture" ) )
                .Combine( Outcome.Consumed );
        }

        var background = State.Scene.Background;
        var backward = name is CommandNames.Undo or CommandNames.UndoAll;
        var result = name switch
        {
            CommandNames.Undo => HistoryEdits.Undo( State.Session, State.Scene.Id, State.Kinds ),
            CommandNames.Redo => HistoryEdits.Redo( State.Session, State.Scene.Id, State.Kinds ),
            CommandNames.UndoAll => HistoryEdits.UndoAll( State.Session, State.Scene.Id, State.Kinds ),
            _ => HistoryEdits.RedoAll( State.Session, State.Scene.Id, State.Kinds )
        };

        var published = result.Success && _owner.Publisher.Publish( result.Value );
        if ( published )
        {
            _owner.Publisher.PruneSelection( );
        }

        var history = State.Session.Histories[State.Scene.Id];
        var stopped = name is CommandNames.UndoAll or CommandNames.RedoAll && published && !(backward ? history.Undo : history.Redo).IsEmpty;
        if ( result.Refusal is EditRefusal.AssetBudget or EditRefusal.AssetLimit || stopped )
        {
            // Undo all and Redo all stop at the first step the image budget refuses, so the message says where they stopped.
            State.Notices.Tell( _owner.UiText.CanvasNotices.HistoryImages( stopped, backward ) );
        }

        return touch.Combine( background != State.Scene.Background ? _owner.Scenes.RefreshForScene( ) : Outcome.Consumed );
    }

    /// <summary>
    /// Property edits repeat through the property path; other actions run their catalogue command again. A name that is not
    /// in the catalogue is refused visibly instead of being looked up.
    /// </summary>
    private Outcome RepeatLastAction( (string Name, object? Value, Modifiers Mods) repeat )
    {
        if ( repeat.Name.StartsWith( StyleCommands.PropertyRepeatPrefix, StringComparison.Ordinal ) && repeat.Value is PropertyValue property )
        {
            return _owner.Styles.RepeatProperty( repeat.Name[StyleCommands.PropertyRepeatPrefix.Length..], property );
        }

        if ( !Commands.All.Any( command => command.Name == repeat.Name ) )
        {
            State.Notices.Tell( _owner.UiText.CanvasNotices.TheLastObjectActionCannotBeRepeated );

            return Outcome.Consumed;
        }

        return _owner.Execute( repeat.Name, repeat.Value, repeat.Mods );
    }

    /// <summary>
    /// The context key never toggles: it shows Properties for a selection, else the canvas menu, as the only context surface. With the context
    /// menu off in Settings, as Wayscriber's context_menu.enabled, the canvas menu stays shut and the notice says why; Properties still opens.
    /// </summary>
    private Outcome ContextKey( )
    {
        if ( !State.Selection.IsEmpty )
        {
            return _owner.Chrome.OpenProperties( );
        }

        if ( !State.Config.Overlay.ContextMenu )
        {
            _owner.Results.Settings( _owner.UiText.Canvas.ContextMenuOff, ConfiguratorFieldTarget.ContextMenu );

            return Outcome.Consumed;
        }

        return _owner.Chrome.OpenContextAt( _owner.Held.Pointer, onObject: false );
    }
}
