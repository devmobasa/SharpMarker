using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Notices;

/// <summary>
/// A notice that offers one or two buttons, shown as a toast at the right end of the status band: its message, then its buttons, each as wide
/// as its label, and the toast as wide as both, up to 480 px, so the message sits by the buttons it offers. Pressing a button and releasing
/// on that same button closes the toast and runs the button; a press elsewhere on the toast does nothing, and the canvas around it stays
/// interactive. It closes after the configured lifetime, paused while hovered, and slides aside from a stroke like the rest of the chrome,
/// and keeps the words it was told in when the language changes. The saved toast is one: it names the saved file and offers Copy path and
/// Open folder.
/// </summary>
internal sealed class NoticeToastSurface : IDodging
{
    /// <summary>The chrome's label face, which a button's label is measured in.</summary>
    private static readonly TextStyle Font = new( FontNames.Sans, 13 );

    /// <summary>Room around a button's label, inside its plate and between its plate and its edges.</summary>
    private const float ButtonPadding = 24;

    private const float MinimumButtonWidth = 64;

    /// <summary>The gap between two buttons, between the last one and the toast's edge, and between the toast and a surface it stands on.</summary>
    private const float Gap = 4;

    private const float Height = 32;

    /// <summary>The widest a toast stands, across the right end of the status band.</summary>
    private const float MaximumWidth = 480;

    /// <summary>The room the toast keeps on the output's edges.</summary>
    private const float Margin = 8;

    /// <summary>How far the message stands inside the toast's left end.</summary>
    private const float MessageInset = 8;

    /// <summary>The padding a left-aligned label keeps clear at each end of its text.</summary>
    private const float LabelPadding = 8;

    private readonly OperationContext _app;

    private readonly string _message;

    private readonly ImmutableArray<NoticeAction> _actions;

    /// <summary>Each button's width, measured once from its label as the toast is told.</summary>
    private readonly ImmutableArray<float> _widths;

    /// <summary>The message's and its buttons' width, measured once as the toast is told, up to the widest a toast stands.</summary>
    private readonly float _width;

    /// <summary>The message's and each button's node owner, made once rather than with every frame.</summary>
    private readonly string _labelOwner;

    private readonly ImmutableArray<string> _buttonOwners;

    private ToastLifetime _lifetime;

    private readonly Func<bool>? _stands;

    /// <summary>The obstacles the dodge reads, kept to be filled in place rather than made anew on every frame of a stroke.</summary>
    private readonly List<Rect2> _obstacles = [];

    /// <summary>The surfaces the toast must not rest on, refilled each time it is placed, as it is on every input.</summary>
    private readonly List<Rect2> _restingObstacles = [];

    /// <summary>Where the toast stood when a button was pressed, until that press ends.</summary>
    private Rect2? _held;

    private string? _pressed;

    internal NoticeToastSurface( OperationContext app, string name, string message, NoticeAction action, NoticeAction? second = null,
        Func<bool>? stands = null )
    {
        _app = app;
        _stands = stands;
        _message = message;
        _actions = second is null ? [action] : [action, second];
        _widths = [.. _actions.Select( button => ButtonWidth( app, button.Label ) )];
        _width = ToastWidth( app, message, _widths );
        _labelOwner = name + LocalNames.Label;
        _buttonOwners = [.. _actions.Select( button => name + LocalNames.Separator + button.Name )];
        _lifetime = new ToastRunning( app.Clock.After( TimeSpan.FromMilliseconds( app.MessageOptions.ToastMs ) ) );
        Id = new( name );
    }

    /// <summary>Whether its buttons still do what its notice says; one that no longer does is closed.</summary>
    internal bool Stands => _stands?.Invoke( ) ?? true;

    public SurfaceId Id { get; }

    public SurfaceTraits Traits => SurfaceTraits.None;

    public int StackOrder => 20;

    public bool WantsKeys => false;

    /// <summary>Where the toast stands; while a button is pressed, where it stood at the press, so the button stays under the pointer.</summary>
    private Rect2 Bounds => _held ?? Placed;

    /// <summary>
    /// The right end of the status band, unless that would put it on a surface that does not move for it: a screenshot's delivery chip, the
    /// recovery notice, which a narrow output brings under it, or the toolbar. Then it stands just above that surface, and above the next
    /// one if that is in the way too, so each is seen and hit where it shows; it drops back once they have gone. Each step goes up, so there
    /// are at most as many as obstacles.
    /// </summary>
    private Rect2 Placed
    {
        get
        {
            var size = _app.Size;
            _app.FillToastRestingObstacles( _restingObstacles );
            var placed = Standing( size, size.Height - Margin );
            var steps = 0;
            while ( steps++ < _restingObstacles.Count && FirstOverlap( placed ) is { } under )
            {
                placed = Standing( size, under.Top - Gap );
            }

            return placed;
        }
    }

    /// <summary>The toast at the band's right end, as wide as it measured, with its bottom at <paramref name="bottom"/>.</summary>
    private Rect2 Standing( Size2 size, float bottom ) => new( MathF.Max( Margin, size.Width - Margin - _width ), MathF.Max( 0, bottom - Height ),
        MathF.Max( Margin, size.Width - Margin ), MathF.Max( 0, bottom ) );

    private Rect2? FirstOverlap( Rect2 placed )
    {
        foreach ( var obstacle in _restingObstacles )
        {
            if ( placed.Intersect( obstacle ) is { IsEmpty: false } )
            {
                return obstacle;
            }
        }

        return null;
    }

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Rect2? Resting => Bounds;

    /// <summary>What the toast must not slide onto while it dodges a stroke, filled afresh each time the dodge asks.</summary>
    public IReadOnlyList<Rect2> Avoid
    {
        get
        {
            _app.FillToastObstacles( this, _obstacles );

            return _obstacles;
        }
    }

    /// <summary>How far the chrome is drawn and hit from where it rests while it slides aside from a stroke.</summary>
    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left && ActionAt( point ) is not null ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && _lifetime is ToastRunning running && tick.Timestamp >= running.Deadline )
        {
            if ( _stands is { } stands && stands( ) )
            {
                var second = _actions.Length > 1 ? _actions[1] : null;
                _app.RememberNotice( new( Id, _message, _actions[0], second, stands ) );
            }

            _app.Close( Id );

            return Outcome.Consumed;
        }

        if ( input is InteractionCanceled or FocusChanged { Gained: false } )
        {
            _pressed = null;
            _held = null;

            return Outcome.Ignored;
        }

        if ( input is not PointerButton { Button: MouseButton.Left } button )
        {
            return Outcome.Ignored;
        }

        var hit = ActionAt( button.Position );
        if ( button.Pressed )
        {
            // A press on a button holds the toast where it is until the press ends, whatever would move it meanwhile, such as a delivery
            // chip coming or going or the output changing size; a slide aside is held by the dodge itself.
            _pressed = hit?.Name;
            _held = hit is null ? null : Placed;

            return Outcome.Consumed;
        }

        // The release is judged where the press was held; the toast takes its new place after it.
        var pressed = _pressed;
        _pressed = null;
        _held = null;
        if ( hit is null || hit.Name != pressed )
        {
            return Outcome.Consumed;
        }

        _app.Close( Id );

        return hit.Run( );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var bounds = Bounds;
        var messageBounds = new Rect2( bounds.Left + MessageInset, bounds.Top, ButtonBounds( 0 ).Left - Gap, bounds.Bottom );
        var label = new WidgetVisual( WidgetKinds.Label, _message );
        builder.Add( new( new( NodeLayer.Overlay, Id.Value, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKinds.Panel, "" ) ) );
        builder.Add( new( new( NodeLayer.Overlay, _labelOwner, 0 ), messageBounds, NodeSpace.Screen, label ) );

        for ( var index = 0; index < _actions.Length; index++ )
        {
            var action = _actions[index];
            var visual = new WidgetVisual( WidgetKinds.ActionButton, action.Label, Pressed: _pressed == action.Name ) { Centered = true };
            builder.Add( new( new( NodeLayer.Overlay, _buttonOwners[index], 0 ), ButtonBounds( index ), NodeSpace.Screen, visual ) );
        }
    }

    public void Reflow( )
    {
        var hovered = _app.MessageOptions.ToastPauseOnHover && _app.UnderPointer( Id );
        if ( hovered && _lifetime is ToastRunning running )
        {
            var remaining = _app.Clock.Elapsed( _app.Clock.Timestamp, Math.Max( _app.Clock.Timestamp, running.Deadline ) );
            Change( new ToastEvent.Entered( remaining ) );
        }
        else if ( !hovered && _lifetime is ToastPaused paused )
        {
            Change( new ToastEvent.Left( _app.Clock.After( paused.Remaining ) ) );
        }
    }

    private void Change( ToastEvent change ) => _lifetime = ToastLifetime.After( _lifetime, change );

    public long? NextDeadline( long now ) => _lifetime is ToastRunning running ? running.Deadline : null;

    private NoticeAction? ActionAt( Point2 point )
    {
        for ( var index = 0; index < _actions.Length; index++ )
        {
            if ( ButtonBounds( index )
                .Contains( point ) )
            {
                return _actions[index];
            }
        }

        return null;
    }

    /// <summary>The buttons stand side by side at the toast's right end, the last one rightmost; a narrow output squeezes the first.</summary>
    private Rect2 ButtonBounds( int index )
    {
        var bounds = Bounds;
        var right = bounds.Right - Gap;
        for ( var later = _actions.Length - 1; later > index; later-- )
        {
            right -= _widths[later] + Gap;
        }

        return new( MathF.Max( bounds.Left, right - _widths[index] ), bounds.Top + 3, MathF.Max( bounds.Left, right ), bounds.Bottom - 3 );
    }

    /// <summary>
    /// The message with its inset and its label's padding, then each button with the gap before it and the one after the last: as wide as
    /// what it says and offers, so the message sits by its buttons, up to the widest a toast stands.
    /// </summary>
    private static float ToastWidth( OperationContext app, string message, ImmutableArray<float> buttons )
    {
        var text = app.TextLayout.Layout( message, Font, null, app.UiText.Language );
        var width = MessageInset + MathF.Ceiling( text.Size.Width ) + 2 * LabelPadding + Gap;
        foreach ( var button in buttons )
        {
            width += button + Gap;
        }

        return MathF.Min( MaximumWidth, width );
    }

    private static float ButtonWidth( OperationContext app, string label )
    {
        var text = app.TextLayout.Layout( label, Font, null, app.UiText.Language );

        return MathF.Max( MinimumButtonWidth, MathF.Ceiling( text.Size.Width ) + ButtonPadding );
    }
}

file static class LocalNames
{
    internal const string Label = ":label";

    internal const string Separator = ":";
}
