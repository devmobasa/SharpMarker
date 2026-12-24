using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// While passthrough is on, a chip says where input goes and is the overlay's own way out: while clicks reach the desktop
/// it is the only part of the overlay that takes input, and the keyboard is the desktop's. Its main button draws, or passes input through
/// again while drawing; its × ends passthrough.
/// </summary>
internal sealed class PassthroughChipSurface( IPassthroughChipContext app, QuestionChip question ) : ISurface
{
    internal const string Name = "passthrough-chip";

    private const int Main = 1;

    private const int Close = 2;

    private int _pressed;

    private DisplayNode[] _nodes = [];

    private (PassthroughLayout Layout, int Pressed, DrawRequest Drawing, string Language) _built;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.Permanent;

    /// <summary>
    /// Above the notices, chips and toasts that may share the top of the output, so none of them takes the clicks meant for the chip. A modal
    /// surface, which would sit higher, ends passthrough, apart from the drawing surfaces.
    /// </summary>
    public int StackOrder => 26;

    public bool WantsKeys => false;

    /// <summary>The label, the main button and ×. A chip too narrow for the label has only the buttons.</summary>
    private static Rect2 Part( Rect2 chip, int index ) => index switch
    {
        Close => new( chip.Right - 36, chip.Top + 4, chip.Right - 4, chip.Bottom - 4 ),
        Main when chip.Width < 220 => new( chip.Left + 4, chip.Top + 4, chip.Right - 40, chip.Bottom - 4 ),
        Main => new( chip.Right - 136, chip.Top + 4, chip.Right - 40, chip.Bottom - 4 ),
        _ => new( chip.Left + 4, chip.Top + 2, chip.Right - 140, chip.Bottom - 2 )
    };

    /// <summary>The chip where <see cref="PassthroughLayout"/> puts it; none while it is hidden.</summary>
    private Rect2? Chip
    {
        get
        {
            if ( question.View is not null )
            {
                return question.Bounds( app.Size );
            }

            return app.Passthrough ? app.PassthroughLayout.Chip : null;
        }
    }

    public bool Contains( Point2 point ) => Chip?.Contains( point ) == true;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is InteractionCanceled or FocusChanged { Gained: false } )
        {
            _pressed = 0;
            question.Release( );

            return Outcome.Ignored;
        }

        if ( input is not PointerButton { Button: MouseButton.Left } button || Chip is not { } chip )
        {
            return Outcome.Ignored;
        }

        if ( question.View is not null )
        {
            _pressed = 0;
            question.Press( chip, button.Position, button.Pressed );

            return Outcome.Consumed;
        }

        // Apart from ×, the whole chip is the main button: until it is used, it is all the overlay offers.
        var part = !chip.Contains( button.Position ) ? 0 :
            Part( chip, Close )
                .Contains( button.Position ) ? Close : Main;

        if ( button.Pressed )
        {
            _pressed = part;

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = 0;

        return pressed == 0 || pressed != part
            ? Outcome.Consumed
            : app.Execute( part == Close ? CommandNames.TogglePassthrough : CommandNames.PassthroughDrawToggle );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( question.View is not null )
        {
            question.Build( builder, layout.Viewport, app.UiText );

            return;
        }

        if ( question.ChipOnly || !app.Passthrough || app.PassthroughLayout is not { Chip: { } chip } shownLayout )
        {
            return;
        }

        var shown = (Layout: shownLayout, Pressed: _pressed, app.Drawing, app.UiText.Language);
        if ( _nodes.Length == 0 || shown != _built )
        {
            _built = shown;
            _nodes = Nodes( chip, shownLayout.Compact, shown.Drawing );
        }

        foreach ( var node in _nodes )
        {
            builder.Add( node );
        }
    }

    /// <summary>What the chip says: where input goes now, and what its main button does.</summary>
    private (string Label, string Button) Texts( DrawRequest drawing, bool compact = false ) => compact
        ? ("", drawing == DrawRequest.Off ? app.UiText.Passthrough.Draw : app.UiText.Passthrough.Pass)
        : drawing switch
        {
            DrawRequest.Sticky => (app.UiText.Passthrough.Drawing, app.UiText.Passthrough.PassThrough),
            DrawRequest.Held => (app.UiText.Passthrough.DrawingHeld, app.UiText.Passthrough.PassThrough),
            DrawRequest.OneStroke => (app.UiText.Passthrough.DrawingOneStroke, app.UiText.Passthrough.PassThrough),
            _ => (app.UiText.Passthrough.ClicksReachTheDesktop, app.UiText.Passthrough.Draw)
        };

    private DisplayNode[] Nodes( Rect2 chip, bool compact, DrawRequest drawing )
    {
        DisplayNode Node( string key, Rect2 bounds, WidgetVisual visual ) =>
            new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, visual with { Centered = true } );

        var (label, button) = Texts( drawing, compact );
        var main = Node( Name + LocalNames.Draw, Part( chip, Main ), new( WidgetKind.ActionButton, button, Pressed: _pressed == Main ) );
        var close = Node( Name + LocalNames.Close, Part( chip, Close ), new( WidgetKind.ActionButton, "×", Pressed: _pressed == Close ) );

        return chip.Width < 220
            ? [Node( Name, chip, new( WidgetKind.Panel, "" ) ), main, close]
            :
            [
                Node( Name, chip, new( WidgetKind.Panel, "" ) ),
                Node( Name + LocalNames.Label, Part( chip, 0 ), new( WidgetKind.Label, label ) ),
                main,
                close
            ];
    }

    public long? NextDeadline( long now ) => question.NextDeadline( now );
}

/// <summary>Whether passthrough lets input reach the desktop, what its drawing was asked to do and where its chip is.</summary>
internal interface IPassthroughChrome
{
    /// <summary>Passthrough lets input reach the desktop; only its chip takes pointer input.</summary>
    bool Passthrough { get; }

    /// <summary>What passthrough's drawing was asked to do, for the chip's label and button.</summary>
    DrawRequest Drawing { get; }

    /// <summary>Where passthrough's chip is and how it shows.</summary>
    PassthroughLayout PassthroughLayout { get; }
}

/// <summary>What passthrough's chip uses.</summary>
internal interface IPassthroughChipContext : IPanelBasics, IPanelCommands, IPassthroughChrome
{
}

file static class LocalNames
{
    internal const string Close = ":close";

    internal const string Draw = ":draw";

    internal const string Label = ":label";
}

/// <summary>What the overlay displays while the caller is waiting for the user to mark.</summary>
public readonly record struct PendingQuestionView( string Text, long Deadline, bool ChipOnly, Func<UiText, string>? Refusal = null );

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
            Node( QuestionChipNames.Panel, chip, new( WidgetKind.Panel, "" ) ),
            Node( QuestionChipNames.Question, caption, new( WidgetKind.NoticeHeading, view.Text ) ),
            Node( QuestionChipNames.Time, countdown, new( WidgetKind.NoticeDetail, text.Capture.QuestionTimeLeft( seconds ) ) ),
            Node( QuestionChipNames.Refusal, details, new( WidgetKind.NoticeDetail, view.Refusal?.Invoke( text ) ?? "" ) ),
            Node( QuestionChipNames.Mark, mark, new( WidgetKind.ActionButton, text.Capture.QuestionMarkNow, Pressed: _pressed == Part.Mark )
                { Centered = true, Primary = true } ),
            Node( QuestionChipNames.Cancel, Button( chip, Part.Cancel ), new( WidgetKind.ActionButton, text.Capture.Cancel, Pressed: _pressed == Part.Cancel )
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

file static class QuestionChipNames
{
    internal const string Panel = "question-chip";

    internal const string Question = "question-chip:question";

    internal const string Time = "question-chip:time";

    internal const string Refusal = "question-chip:refusal";

    internal const string Mark = "question-chip:mark";

    internal const string Cancel = "question-chip:cancel";
}
