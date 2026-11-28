using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// The drawing request and one-stroke drawing in passthrough: the arm is used up once a drawing action finishes successfully — a stroke or
/// shape committed, a polygon completed, a callout placed, a text finished with content — or once a laser trail is released. Empty or
/// refused edits, cancelled gestures, Undo and Redo leave it armed. It is told apart by history: a finished action adds a step that was in
/// no history when the arm was set, while Undo and Redo only move steps that were.
/// </summary>
internal sealed partial class PassthroughController
{
    /// <summary>What drawing was asked to do, with what one stroke keeps; <see cref="Change"/> is its only writer.</summary>
    private DrawingArm _arm = DrawingArm.None;

    /// <summary>
    /// The only writer of the drawing request: takes the change, publishes the request with its generation for the App and the chip, then
    /// stops drawing or tells that the one action was drawn, as the change says.
    /// </summary>
    private Outcome Change( DrawingEvent change )
    {
        var step = _arm.After( change );
        _arm = step.Next;
        State.Drawing = new( RequestOf( _arm ), _arm.Generation );

        return step.Work switch
        {
            DrawingWork.Stop => StopDrawing( ),
            DrawingWork.StrokeDrawn => StrokeDrawn( ),
            _ => Outcome.Consumed
        };
    }

    private static DrawRequest RequestOf( DrawingArm arm ) => arm switch
    {
        DrawingArm.Held => DrawRequest.Held,
        DrawingArm.Sticky => DrawRequest.Sticky,
        DrawingArm.OneStroke => DrawRequest.OneStroke,
        _ => DrawRequest.Off
    };

    /// <summary>Every history step there is now, of every page: one stroke is the first action that adds a step not among them.</summary>
    private HashSet<HistoryStep> HistorySteps( ) =>
        new( State.Session.Histories.Values.SelectMany( history => history.Undo.Concat( history.Redo ) ), ReferenceEqualityComparer.Instance );

    /// <summary>A laser trail released while one stroke is armed uses the arm, as a stroke would.</summary>
    internal void ObserveDrawing( InputEvent input )
    {
        if ( _owner.Canvas.Presentation.Mode != PresentationMode.Laser )
        {
            Change( DrawingEvent.NotLaser );
        }
        else if ( input is PointerButton { Button: MouseButton.Left, Pressed: true } )
        {
            // Only a press the canvas took is a trail; the chip, a panel or a field opened over the canvas takes its own presses.
            Change( new DrawingEvent.LaserPressed( Router.Captured?.Value == SurfaceNames.Canvas ) );
        }
        else if ( input is PointerButton { Button: MouseButton.Left, Pressed: false } )
        {
            Change( DrawingEvent.LaserUp );
        }
    }

    /// <summary>Uses the arm once the action that committed a new history step has finished, text included.</summary>
    private void SettleStroke( )
    {
        if ( _arm is not DrawingArm.OneStroke || _owner.Canvas.HasGesture || Router.TextInput is not null || LastStep( ) is not { } last )
        {
            return;
        }

        Change( new DrawingEvent.Settled( last ) );
    }

    /// <summary>The latest history step of the page shown, if it has one.</summary>
    private HistoryStep? LastStep( )
    {
        if ( !State.Session.Histories.TryGetValue( State.Session.Document.Active.Id, out var history ) || history.Undo.Length == 0 )
        {
            return null;
        }

        return history.Undo[^1];
    }

    private Outcome StrokeDrawn( )
    {
        State.Notices.Tell( _owner.UiText.ChromeNotices.PassingThroughOneStrokeDrawn );

        return Outcome.Consumed;
    }
}
