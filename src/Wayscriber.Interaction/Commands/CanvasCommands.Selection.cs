using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Notices;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using ProtocolNames = Wayscriber.Interaction.Names.ProtocolNames;

namespace Wayscriber.Interaction.Commands;

internal sealed partial class CanvasCommands
{
    internal Outcome Organize( string name, object? value, Modifiers mods )
    {
        _owner.FinishImageCrop( true );
        var before = State.Scene;
        EditResult<Scene> result;
        if ( name.StartsWith( ProtocolNames.NudgeSelection, StringComparison.Ordinal ) )
        {
            // Wayscriber's large nudges, on PageUp and PageDown, take the step Shift gives the arrows.
            var large = mods.HasFlag( Modifiers.Shift ) || name is CommandNames.NudgeSelectionUpLarge or CommandNames.NudgeSelectionDownLarge;
            var amount = (large ? 10 : 1) / State.Viewport.Zoom;
            var delta = name switch
            {
                CommandNames.NudgeSelectionUp or CommandNames.NudgeSelectionUpLarge => new Vector2( 0, -amount ),
                CommandNames.NudgeSelectionDown or CommandNames.NudgeSelectionDownLarge => new( 0, amount ),
                CommandNames.NudgeSelectionLeft => new( -amount, 0 ),
                _ => new( amount, 0 )
            };

            result = SceneEdits.Move( before, State.Selection, delta );
        }
        else if ( IsEdgeMove( name ) )
        {
            result = EdgeOffset( name ) is { } offset ? SceneEdits.Move( before, State.Selection, offset ) : new( before, EditRefusal.NoChange );
        }
        else if ( Arrange( name, before ) is { } arranged )
        {
            result = arranged;
        }
        else
        {
            result = name switch
            {
                CommandNames.DeleteSelected => SceneEdits.Remove( before, State.Selection ),
                CommandNames.DuplicateSelected => SceneEdits.Duplicate( before, State.Selection, new( 12 / State.Viewport.Zoom, 12 / State.Viewport.Zoom ),
                    State.Kinds ),
                CommandNames.GroupSelection => SceneEdits.Group( before, State.Selection ),
                CommandNames.UngroupSelection => SceneEdits.Ungroup( before, State.Selection ),
                CommandNames.LockSelection => SceneEdits.Lock( before, State.Selection ),
                CommandNames.UnlockSelection => SceneEdits.Unlock( before, State.Selection ),
                CommandNames.BringSelectionForward => SceneEdits.Reorder( before, State.Selection, OrderOperation.Forward ),
                CommandNames.SendSelectionBackward => SceneEdits.Reorder( before, State.Selection, OrderOperation.Backward ),
                CommandNames.BringSelectionToFront => SceneEdits.Reorder( before, State.Selection, OrderOperation.ToFront ),
                CommandNames.SendSelectionToBack => SceneEdits.Reorder( before, State.Selection, OrderOperation.ToBack ),
                _ => new( before, EditRefusal.InvalidValue )
            };
        }

        var squash = name.StartsWith( ProtocolNames.NudgeSelection, StringComparison.Ordinal ) && _owner.NudgeSquash is { } held
            ? held + ":" + name + ":" + State.Scene.Id + ":" + string.Join( ",", State.Selection )
            : null;

        var intent = name == CommandNames.DuplicateSelected ? PublicationIntent.NewContent : PublicationIntent.Edit;
        Action? onPublished = null;
        if ( name == CommandNames.DuplicateSelected )
        {
            onPublished = ( ) => CompleteDuplication( before, result.Value, value, mods );
        }

        var outcome = _owner.Publisher.Apply( result, Commands.Get( name )
            .Label, out var published, squash, intent: intent, onPublished: onPublished );

        if ( published && name is not (CommandNames.LockSelection or CommandNames.UnlockSelection or CommandNames.DuplicateSelected) )
        {
            _owner.Publisher.WarnSkippedLocks( );
        }

        if ( published &&
             (name.StartsWith( LocalNames.Nudge, StringComparison.Ordinal ) ||
              name is CommandNames.BringSelectionForward
                  or CommandNames.SendSelectionBackward
                  or CommandNames.BringSelectionToFront
                  or CommandNames.SendSelectionToBack) )
        {
            _owner.Repeat = (name, value, mods);
        }

        return outcome;
    }

    private void CompleteDuplication( Scene before, Scene after, object? value, Modifiers mods )
    {
        if ( State.Scene.Id != before.Id )
        {
            return;
        }

        _owner.Publisher.WarnSkippedLocks( );

        var old = before
            .Shapes.Select( shape => shape.Id )
            .ToHashSet( );

        _owner.Publisher.Select( after
            .Shapes.Where( shape => !old.Contains( shape.Id ) )
            .Select( shape => shape.Id ) );

        _owner.Repeat = (CommandNames.DuplicateSelected, value, mods);
    }

    private EditResult<Scene>? Arrange( string name, Scene scene )
    {
        if ( name is CommandNames.DistributeHorizontally or CommandNames.DistributeVertically )
        {
            return SceneEdits.Distribute( scene, State.Selection, name == CommandNames.DistributeHorizontally, State.Kinds, State.ShapeContext );
        }

        return AlignEdgeOf( name ) is { } edge ? SceneEdits.Align( scene, State.Selection, edge, State.Kinds, State.ShapeContext ) : null;
    }

    private static AlignEdge? AlignEdgeOf( string name ) => name switch
    {
        CommandNames.AlignLeft => AlignEdge.Left,
        CommandNames.AlignCenter => AlignEdge.Center,
        CommandNames.AlignRight => AlignEdge.Right,
        CommandNames.AlignTop => AlignEdge.Top,
        CommandNames.AlignMiddle => AlignEdge.Middle,
        CommandNames.AlignBottom => AlignEdge.Bottom,
        _ => null
    };

    private static bool IsEdgeMove( string name ) =>
        name is CommandNames.MoveSelectionToStart or CommandNames.MoveSelectionToEnd or CommandNames.MoveSelectionToTop or CommandNames.MoveSelectionToBottom;

    /// <summary>
    /// Wayscriber's edge moves: the editable selection's bounds meet that edge of the visible area, whatever the zoom. Null when nothing
    /// selected can move or it is already there: within a hundredth of a screen pixel, so float rounding never records a second step.
    /// </summary>
    private Vector2? EdgeOffset( string name )
    {
        var movable = SelectionLookup
            .Shapes( State.Index, State.Selection )
            .Where( shape => !shape.Locked );

        if ( State.Kinds.SelectionBounds( movable, State.ShapeContext ) is not { } bounds )
        {
            return null;
        }

        var view = State.Viewport;
        var topLeft = view.ToScene( new Point2( 0, 0 ) );
        var bottomRight = view.ToScene( new Point2( view.Size.Width, view.Size.Height ) );
        var offset = name switch
        {
            CommandNames.MoveSelectionToStart => new Vector2( topLeft.X - bounds.Left, 0 ),
            CommandNames.MoveSelectionToEnd => new( bottomRight.X - bounds.Right, 0 ),
            CommandNames.MoveSelectionToTop => new( 0, topLeft.Y - bounds.Top ),
            _ => new( 0, bottomRight.Y - bounds.Bottom )
        };

        return (offset * view.Zoom).Length < AtEdge ? null : offset;
    }

    /// <summary>
    /// App commands open a companion window, check for updates or exit. Only <c>exit</c> leaves the overlay; every other App command has a
    /// row of its own, so a new App command cannot fall through to an exit. The palette's commands are the palette's, and come here only with
    /// a value it does not take.
    /// </summary>
    internal static CommandTable<CanvasCommands> AppHandlers { get; } = new(
    [
        (CommandNames.FocusNextOutput, static ( _, _ ) => Outcome.With( new FocusOutput( true ) )),
        (CommandNames.FocusPrevOutput, static ( _, _ ) => Outcome.With( new FocusOutput( false ) )),
        (CommandNames.OpenInterfaceLanguage,
            static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( UiLanguageNames.Section, ConfiguratorFieldTarget.Language )),
        (CommandNames.OpenConfigurator, static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( )),
        (CommandNames.OpenConfiguratorKeybindings, static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.Keybindings )),
        (CommandNames.OpenConfiguratorBoards, static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.Boards )),
        (CommandNames.OpenConfiguratorPresets, static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.Presets )),
        (CommandNames.OpenConfiguratorOnboardingHints,
            static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.Overlay, ConfiguratorFieldTarget.OnboardingHints )),
        (CommandNames.OpenWhatsNew, static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.WhatsNew )),
        (CommandNames.OpenInputHudSettings,
            static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.InputHud, ConfiguratorFieldTarget.InputHud )),
        (CommandNames.OpenClickHighlightSettings,
            static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.ClickHighlight, ConfiguratorFieldTarget.ClickHighlight )),
        (CommandNames.OpenSessionSettings, static ( canvas, _ ) => canvas.Chrome.OpenConfigurator( ConfiguratorSections.Session )),
        (CommandNames.OpenCaptureFolder, static ( canvas, _ ) => canvas.Chrome.OpenCaptureFolder( )),
        (CommandNames.OpenAbout, static ( canvas, _ ) => canvas.Chrome.OpenAbout( )),
        (CommandNames.CheckUpdates, static ( _, _ ) => Outcome.With( new CheckForUpdates( ) )),
        (CommandNames.ShowActivity, static ( canvas, _ ) => canvas.Chrome.TogglePanel( ActivitySurface.Name )),
        (CommandNames.CopyDebugInfo, static ( _, _ ) => Outcome.With( new CopyDebugInfo( ) )),
        (CommandNames.OpenLogFolder, static ( canvas, _ ) => canvas.Chrome.OpenLogFolder( )),
        (CommandNames.ReplayTour, static ( canvas, _ ) => canvas._owner.Onboarding.ReplayTour( )),
        (CommandNames.Exit, static ( canvas, _ ) => canvas.ExitOverlay( ))
    ] );

    private Outcome AppCommand( CommandCall call ) => AppHandlers.Run( this, call ) ?? RefuseAppCommand( );

    /// <summary>An App command without a handler is refused visibly; it never falls through to closing the overlay.</summary>
    private Outcome RefuseAppCommand( )
    {
        State.Notices.Tell( _owner.UiText.CanvasNotices.ThisCommandIsNotAvailableInTheOverlay );

        return Outcome.Consumed;
    }

    internal Outcome ExitOverlay( )
    {
        if ( State.TextExitGuard > State.Clock.Timestamp )
        {
            State.Notices.Tell( _owner.UiText.CanvasNotices.TextKeptWaitAMomentBeforeClosing );

            return Outcome.Consumed;
        }

        return _owner
            .Redactions.Fail( deliberate: true )
            .Combine( _owner.EndInProgress( InProgress.Text | InProgress.Capture, "Exit", exitText: true ) )
            .Combine( Outcome.With( new Exit( "Requested" ) ) );
    }

    private const float AtEdge = 0.01f;
}

file static class LocalNames
{
    internal const string Nudge = "nudge_";
}
