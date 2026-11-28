using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// Clicks on objects, as Wayscriber's select press tells them. A press on an object that drags nothing and is released within the click
/// radius is a click, and the second click in a row on one object opens it at its release, so a click and then a quick drag still moves.
/// The two clicks pair only with nothing between them, no key, command, wheel turn, other press or pointer leaving, and they still pair
/// when the first click revealed a handle under the pointer.
/// </summary>
internal sealed partial class SelectionGestures
{
    /// <summary>How far apart in time two presses on one object still make a double click.</summary>
    private static readonly TimeSpan DoubleClickTime = TimeSpan.FromMilliseconds( 400 );

    /// <summary>
    /// The click radius in pixels: a press that travels this far is a drag, and two clicks on one object landing at most this far apart make
    /// a double click.
    /// </summary>
    private const float DoubleClickPixels = 6;

    /// <summary>
    /// A press on an object waiting for its release: where and when it began, whether a click came just before, Shift, and whether the
    /// pointer has left the click radius since, which makes the press a drag even when it comes back.
    /// </summary>
    private readonly record struct ObjectPress( ShapeId Id, Point2 Point, long Time, bool Second, bool Shift, bool Dragged = false );

    private ObjectPress? _press;

    /// <summary>The last click on an object: where and when it was pressed, and the user's action count at its release.</summary>
    private readonly ClickSequence _clicks = new( DoubleClickTime, DoubleClickPixels );

    /// <summary>The object the last click was on.</summary>
    private ShapeId _clickedShape;

    /// <summary>
    /// Follows the pointer during a select press on an object: once it reaches the click radius, where a second press's move, resize, turn
    /// or bend begins, the press is a drag.
    /// </summary>
    internal void Track( Point2 position )
    {
        if ( _press is { Dragged: false } press && (press.Point - position).Length >= DoubleClickPixels )
        {
            _press = press with { Dragged = true };
        }
    }

    /// <summary>
    /// Ends a select press on an object at its release. A press whose pointer left the click radius is a drag, even back where it began, and
    /// so is one whose gesture edited the drawing; neither is a click. A click right after a click on the same object opens it.
    /// </summary>
    internal Outcome Release( Point2 position, bool edited )
    {
        if ( _press is not { } press )
        {
            return Outcome.Ignored;
        }

        _press = null;
        if ( press.Dragged || edited || (press.Point - position).Length >= DoubleClickPixels )
        {
            return Outcome.Ignored;
        }

        if ( !press.Second )
        {
            _clicks.Record( press.Point, press.Time, actions: State.Actions );
            _clickedShape = press.Id;

            return Outcome.Ignored;
        }

        if ( !State.Index.TryGet( press.Id, out var shape ) || shape is null )
        {
            return Outcome.Ignored;
        }

        return OpenDoubleClicked( shape, press.Shift );
    }

    /// <summary>A press that another action ended while it was held is no click.</summary>
    internal void CancelPress( )
    {
        _press = null;
        _clicks.Forget( );
    }

    /// <summary>
    /// The object of the last click when this press makes a double click with it: the very next thing the user did, near enough and soon
    /// enough. The press decides which object it lands on, as what the click revealed may cover that object now.
    /// </summary>
    private ShapeId? FirstClickOf( PointerButton input )
    {
        if ( !_clicks.Follows( input.Position, input.Timestamp, State.Clock, State.Actions ) )
        {
            return null;
        }

        return _clickedShape;
    }

    /// <summary>A press on an object: Shift toggles it and its group, a selected object keeps the selection, another object becomes it.</summary>
    private void SelectOnPress( Shape hit, bool shift )
    {
        if ( shift )
        {
            var group = SceneIndex
                .For( State.Scene )
                .ExpandGroups( [hit.Id] );

            app.Select( State.Selection.Contains( hit.Id ) ? State.Selection.Except( group ) : State.Selection.Concat( group ), hit.Id );
        }
        else if ( State.Selection.Contains( hit.Id ) )
        {
            app.Select( State.Selection, hit.Id );
        }
        else
        {
            app.Select( [hit.Id], hit.Id );
        }
    }

    /// <summary>
    /// A double click opens the object, as Wayscriber's does: a text or note for typing, an image for cropping, and anything else, a locked
    /// object or several in Properties, where a locked one can be unlocked. Shift keeps the rest of the selection, so their shared properties
    /// open together; otherwise the double click narrows the selection to the object and its group.
    /// </summary>
    private Outcome OpenDoubleClicked( Shape hit, bool keepSelection )
    {
        app.Select( keepSelection ? State.Selection.Append( hit.Id ) : [hit.Id], hit.Id );
        if ( State.Selection.Length != 1 || IsLocked( hit ) )
        {
            return app.OpenProperties( );
        }

        var capabilities = State
            .Kinds.For( hit ).Capabilities;

        if ( capabilities.HasFlag( ShapeCapabilities.Text ) )
        {
            return app.Execute( CommandNames.EditSelectionText );
        }

        return capabilities.HasFlag( ShapeCapabilities.Image ) ? app.Execute( CommandNames.CropImage ) : app.OpenProperties( );
    }

    /// <summary>Whether the object or a member of its group is locked, so that it opens in Properties, where it can be unlocked.</summary>
    private bool IsLocked( Shape shape ) => shape.Locked ||
                                            shape.Group is { } group && State.Scene.Shapes.Any( member => member.Group == group && member.Locked );
}
