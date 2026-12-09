using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Presentation;

/// <summary>The question replaces the contents of the existing passthrough chip while a caller waits.</summary>
internal sealed class QuestionChip( InteractionClock clock )
{
    private const float Width = 440;

    private const float Height = 68;

    private const float Margin = 8;

    private const float ButtonWidth = 86;

    private const float CountdownWidth = 93;

    internal PendingQuestionView? View { get; private set; }

    internal bool ChipOnly { get; private set; }

    private Action<bool>? _answer;

    private enum Part
    {
        None, Mark, Cancel
    }

    private Part _pressed;

    private (Rect2 Bounds, PendingQuestionView View, string Language, int Seconds, Part Pressed) _built;

    private DisplayNode[] _nodes = [];

    internal void Set( PendingQuestionView? view, Action<bool> answer, bool keepEmpty )
    {
        View = view;
        ChipOnly = view?.ChipOnly ?? keepEmpty;
        _answer = answer;
        _pressed = Part.None;
    }

    internal void EndShowing( ) => ChipOnly = View is { ChipOnly: true };

    internal Rect2 Bounds( Size2 size )
    {
        var width = MathF.Floor( Math.Clamp( size.Width - 2 * Margin, 0, Width ) );
        var height = MathF.Floor( Math.Clamp( size.Height - 2 * Margin, 0, Height ) );
        var left = MathF.Floor( (size.Width - width) / 2 );

        return new( left, Margin, left + width, Margin + height );
    }

    internal void Press( Rect2 bounds, Point2 point, bool pressed )
    {
        var part = ButtonAt( bounds, point );
        if ( pressed )
        {
            _pressed = part;

            return;
        }

        var held = _pressed;
        _pressed = Part.None;
        if ( held != Part.None && held == part )
        {
            _answer?.Invoke( held == Part.Mark );
        }
    }

    internal void Release( ) => _pressed = Part.None;

    private static Part ButtonAt( Rect2 bounds, Point2 point )
    {
        if ( Button( bounds, Part.Mark ).Contains( point ) )
        {
            return Part.Mark;
        }

        return Button( bounds, Part.Cancel ).Contains( point ) ? Part.Cancel : Part.None;
    }

    private static Rect2 Button( Rect2 bounds, Part part )
    {
        var width = MathF.Min( ButtonWidth, bounds.Width / 2 );
        var right = part == Part.Mark ? bounds.Right - width : bounds.Right;
        var inset = MathF.Min( Margin / 2, bounds.Height / 2 );

        return new( right - width, bounds.Top + bounds.Height / 2, right, bounds.Bottom - inset );
    }

    internal void Build( DisplayListBuilder builder, Size2 size, UiText text )
    {
        if ( View is not { } view )
        {
            return;
        }

        var bounds = Bounds( size );
        var remaining = SecondsLeft( clock.Timestamp, view.Deadline );
        var shown = (bounds, view, text.Language, remaining, _pressed);
        if ( _nodes.Length == 0 || shown != _built )
        {
            _built = shown;
            _nodes = Nodes( bounds, view, text, remaining );
        }

        foreach ( var node in _nodes )
        {
            builder.Add( node );
        }
    }

    private DisplayNode[] Nodes( Rect2 chip, PendingQuestionView view, UiText text, int seconds )
    {
        var middle = chip.Top + chip.Height / 2;
        var caption = new Rect2( chip.Left, chip.Top, chip.Right - MathF.Min( CountdownWidth, chip.Width / 2 ), middle );
        var countdown = new Rect2( caption.Right, chip.Top, chip.Right, middle );
        var mark = Button( chip, Part.Mark );
        var details = new Rect2( chip.Left, middle, mark.Left, chip.Bottom );

        return
        [
            Node( LocalNames.Panel, chip, new( WidgetKinds.Panel, "" ) ),
            Node( LocalNames.Question, caption, new( WidgetKinds.NoticeHeading, view.Text ) ),
            Node( LocalNames.Time, countdown, new( WidgetKinds.NoticeDetail, text.Capture.QuestionTimeLeft( seconds ) ) ),
            Node( LocalNames.Refusal, details, new( WidgetKinds.NoticeDetail, view.Refusal?.Invoke( text ) ?? "" ) ),
            Node( LocalNames.Mark, mark, new( WidgetKinds.ActionButton, text.Capture.QuestionMarkNow, Pressed: _pressed == Part.Mark )
                { Centered = true, Primary = true } ),
            Node( LocalNames.Cancel, Button( chip, Part.Cancel ), new( WidgetKinds.ActionButton, text.Capture.Cancel, Pressed: _pressed == Part.Cancel )
                { Centered = true } )
        ];
    }

    private static DisplayNode Node( string id, Rect2 bounds, WidgetVisual visual ) =>
        new( new( NodeLayer.Overlay, id, 0 ), bounds, NodeSpace.Screen, visual );

    internal long? NextDeadline( long now )
    {
        if ( View is not { } view || view.Deadline <= now )
        {
            return null;
        }

        return view.Deadline - clock.After( 0, TimeSpan.FromSeconds( SecondsLeft( now, view.Deadline ) - 1 ) );
    }

    private int SecondsLeft( long now, long deadline ) => ( int ) Math.Max( 0, Math.Ceiling( clock.Elapsed( now, deadline ).TotalSeconds ) );
}

file static class LocalNames
{
    internal const string Panel = "question-chip";

    internal const string Question = "question-chip:question";

    internal const string Time = "question-chip:time";

    internal const string Refusal = "question-chip:refusal";

    internal const string Mark = "question-chip:mark";

    internal const string Cancel = "question-chip:cancel";
}
