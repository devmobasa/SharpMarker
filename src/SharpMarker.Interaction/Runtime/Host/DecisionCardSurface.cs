using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The persistent condition card. Keyboard claims exist only after explicit focus; the canvas stays interactive.</summary>
internal sealed class DecisionCardSurface( DecisionCardContext app, DecisionBoard board, DecisionBoard.Entry entry ) : IDodging
{
    private const float Inset = 8;

    private const float Width = 452;

    private const float Height = 96;

    private const float QuestionDisclosureHeight = 22;

    private const float BottomGap = 36;

    private const float ButtonHeight = 30;

    /// <summary>The space between two neighbouring buttons of the row.</summary>
    private const float ButtonGap = 4;

    /// <summary>The painter keeps this much of each end of a left-aligned label clear of its text.</summary>
    private const float LabelPadding = 8;

    /// <summary>What the card adds to its message's width: the inset and the label's padding at each end.</summary>
    private const float LabelRoom = 2 * (Inset + LabelPadding);

    /// <summary>A problem's warning bar is this wide, at the start of the message, inside the label's padding so the text keeps its place.</summary>
    private const float MarkWidth = 3;

    /// <summary>The heading is semibold; its details are a size smaller, in the quieter ink the painter gives them.</summary>
    private static readonly TextStyle HeadingFont = new( SharpMarker.Domain.FontNames.Sans, 13, 600 );

    private static readonly TextStyle DetailFont = new( SharpMarker.Domain.FontNames.Sans, 12 );

    /// <summary>The message as its heading and its details, made once for each decision, state and place in the queue.</summary>
    private (Decision Value, DecisionState State, int Count, string Heading, string Detail)? _message;

    /// <summary>The wider of the message's two lines, measured once for each message and language.</summary>
    private ((string Heading, string Detail, string Language) Key, float Width)? _measured;

    private int? _pressed;

    private int _focus;

    private bool _focused;

    private readonly List<Rect2> _obstacles = [];

    /// <summary>The card's nodes, as last laid out.</summary>
    private readonly List<DisplayNode> _nodes = [];

    /// <summary>What the nodes were laid out for: the card's place, its decision and state, the queue, the press, the focus and the language.</summary>
    private (Rect2 Bounds, Decision Value, DecisionState State, int Count, int? Pressed, bool Focused, int Focus, string Language)? _laidFor;

    internal DecisionBoard.Entry Entry => entry;

    public SurfaceId Id { get; } = new( entry.Value.Kind == DecisionKind.DamagedCopies ? SurfaceNames.DamagedSessionCopyNotice : SurfaceNames.Recoveries );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

    public bool WantsKeys => _focused;

    public long KeyboardFocusVersion { get; private set; }

    public int StackOrder => 25;

    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Rect2? Resting => LayoutBounds;

    public IReadOnlyList<Rect2> Avoid
    {
        get
        {
            _obstacles.Clear( );
            if ( app.ToolbarBounds is { } toolbar )
            {
                _obstacles.Add( toolbar );
            }

            return _obstacles;
        }
    }

    internal Rect2 LayoutBounds
    {
        get
        {
            var viewport = app.Size;
            var desired = MathF.Max( Width, MessageWidth( ) + LabelRoom );
            var width = MathF.Min( desired, MathF.Max( 0, viewport.Width - 2 * Inset ) );
            var left = Inset;
            var height = IsQuestion ? Height + QuestionDisclosureHeight : Height;
            var top = MathF.Max( 0, viewport.Height - BottomGap - height );
            switch ( app.Position )
            {
                case DecisionPosition.BottomRight:
                    left = MathF.Max( 0, viewport.Width - Inset - width );

                    break;
                case DecisionPosition.TopCenter:
                    left = MathF.Max( 0, (viewport.Width - width) / 2 );
                    top = Inset;

                    break;
            }

            return new( left, top, left + width, MathF.Min( viewport.Height, top + height ) );
        }
    }

    private int Buttons => entry.State is DecisionConfirming ? 3 : entry.Value.Actions.Length + 1;

    private bool IsQuestion => entry.Value.Kind == DecisionKind.ScreenQuestion;

    /// <summary>
    /// The message as a heading over its details: the text before its first separator, then the rest, with the card's place in the queue at
    /// their end. A message with no separator is a heading alone.
    /// </summary>
    private (string Heading, string Detail) Lines
    {
        get
        {
            if ( _message is { } cached && ReferenceEquals( cached.Value, entry.Value ) && cached.State == entry.State && cached.Count == board.Count )
            {
                return (cached.Heading, cached.Detail);
            }

            var message = ComposeMessage( );
            var heading = message;
            var detail = "";
            var separator = message.IndexOf( StatusVisual.Separator, StringComparison.Ordinal );
            if ( separator >= 0 )
            {
                heading = message[..separator];
                detail = message[(separator + StatusVisual.Separator.Length)..];
            }

            _message = (entry.Value, entry.State, board.Count, heading, detail);

            return (heading, detail);
        }
    }

    /// <summary>The decision's message, or the question a destructive action asks; with more cards waiting, its place among them.</summary>
    private string ComposeMessage( )
    {
        if ( entry.State is DecisionConfirming confirming )
        {
            return entry.Value.Actions[confirming.Action].Confirmation!;
        }

        var message = entry.Value.Message;
        if ( board.Count > 1 && !IsQuestion )
        {
            message += StatusVisual.Separator + app.UiText.Decisions.Position( 1, board.Count );
        }

        return message;
    }

    /// <summary>The widest line on the card, measured in the face that paints it.</summary>
    private float MessageWidth( )
    {
        var (heading, detail) = Lines;
        var key = (heading, detail, app.UiText.Language);
        if ( _measured is { } cached && cached.Key == key )
        {
            return cached.Width;
        }

        var width = MathF.Max( Measure( heading, HeadingFont ), Measure( detail, DetailFont ) );
        if ( IsQuestion )
        {
            width = MathF.Max( width, Measure( app.UiText.Capture.QuestionOriginalPixels, DetailFont ) );
        }

        _measured = (key, width);

        return width;
    }

    private float Measure( string text, TextStyle font ) => app.TextLayout.Layout( text, font, null, app.UiText.Language ).Size.Width;

    internal void Focus( )
    {
        _focused = true;
        _focus = entry.State is DecisionConfirming ? 1 : 0;
        KeyboardFocusVersion++;
    }

    internal void Blur( )
    {
        if ( _focused )
        {
            _focused = false;
            KeyboardFocusVersion++;
        }
    }

    public bool WantsKey( KeyEvent key ) =>
        _focused && NavigationModifiers( key ) && NavigationKey( key.Key ) &&
        (entry.Value.Kind != DecisionKind.ScreenQuestion || key.Key is not (KeyCode.Enter or KeyCode.Escape));

    private static bool NavigationModifiers( KeyEvent key ) => key.Mods == Modifiers.None || key.Key == KeyCode.Tab && key.Mods == Modifiers.Shift;

    private static bool NavigationKey( KeyCode key ) => key is KeyCode.Tab or KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.ArrowUp
        or KeyCode.ArrowDown or KeyCode.Enter or KeyCode.Space or KeyCode.Escape;

    public bool Contains( Point2 point ) => LayoutBounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is FocusChanged { Gained: false } or InteractionCanceled )
        {
            _pressed = null;
            Blur( );

            return Outcome.Ignored;
        }

        if ( input is KeyEvent key && WantsKey( key ) )
        {
            return Keyboard( key );
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            var hit = ButtonAt( button.Position );
            if ( button.Pressed )
            {
                _pressed = hit;
                Focus( );

                return Outcome.Consumed;
            }

            var pressed = _pressed;
            _pressed = null;

            return hit is { } index && hit == pressed ? Activate( index ) : Outcome.Consumed;
        }

        return Outcome.Ignored;
    }

    private Outcome Keyboard( KeyEvent key )
    {
        if ( !key.Pressed )
        {
            return Outcome.Consumed;
        }

        if ( key.Key == KeyCode.Escape )
        {
            board.Later( entry );

            return Outcome.Consumed;
        }

        if ( key.Key is KeyCode.Enter or KeyCode.Space )
        {
            return key.Repeat ? Outcome.Consumed : Activate( _focus );
        }

        var backwards = key.Key is KeyCode.ArrowLeft or KeyCode.ArrowUp || key.Mods.HasFlag( Modifiers.Shift );
        _focus = (_focus + (backwards ? Buttons - 1 : 1)) % Buttons;
        KeyboardFocusVersion++;

        return Outcome.Consumed;
    }

    private Outcome Activate( int index )
    {
        _focus = 0;
        if ( index == Buttons - 1 )
        {
            board.Later( entry );

            return Outcome.Consumed;
        }

        if ( entry.State is DecisionConfirming confirming )
        {
            if ( index == 1 )
            {
                board.Keep( entry );

                return Outcome.Consumed;
            }

            return board.Activate( entry, confirming.Action );
        }

        var result = board.Activate( entry, index );
        if ( entry.State is DecisionConfirming )
        {
            _focus = 1;
        }

        return result;
    }

    private int? ButtonAt( Point2 point )
    {
        for ( var index = 0; index < Buttons; index++ )
        {
            if ( ButtonBounds( index ).Contains( point ) )
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>The row spans the card between its insets, the message's edges, in equal shares with a fixed gap between buttons.</summary>
    private Rect2 ButtonBounds( int index )
    {
        var bounds = LayoutBounds;
        var width = MathF.Max( 0, (bounds.Width - 2 * Inset - (Buttons - 1) * ButtonGap) / Buttons );
        var left = bounds.Left + Inset + index * (width + ButtonGap);

        return new( left, bounds.Bottom - ButtonHeight - Inset, left + width, bounds.Bottom - Inset );
    }

    /// <summary>
    /// The card stays while the owner draws, so it adds the nodes it last laid out and lays them out again only when what they show changed;
    /// each frame of a stroke drawn beside the card then makes no visual, node or key of its own.
    /// </summary>
    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var bounds = LayoutBounds;
        var shown = (bounds, entry.Value, entry.State, board.Count, _pressed, _focused, _focus, app.UiText.Language);
        if ( shown != _laidFor )
        {
            _laidFor = shown;
            Lay( bounds );
        }

        foreach ( var node in _nodes )
        {
            builder.Add( node );
        }
    }

    /// <summary>The panel, a problem's warning bar, the message and the button row.</summary>
    private void Lay( Rect2 bounds )
    {
        _nodes.Clear( );
        _nodes.Add( new( new( NodeLayer.Overlay, Id.Value, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKinds.Panel, "" ) ) );

        var label = new Rect2( bounds.Left + Inset, bounds.Top + Inset, bounds.Right - Inset, bounds.Bottom - ButtonHeight - 2 * Inset );
        LayMark( label );
        LayMessage( label );

        for ( var index = 0; index < Buttons; index++ )
        {
            var caption = Caption( index );
            var role = RoleAt( index );
            var visual = new WidgetVisual( WidgetKinds.ActionButton, caption, Pressed: _pressed == index, Focused: _focused && _focus == index )
            {
                Centered = true,
                Primary = role == DecisionRole.Primary,
                Destructive = role == DecisionRole.Destructive
            };
            _nodes.Add( new( new( NodeLayer.Overlay, ActionOwner( index ), 0 ), ButtonBounds( index ), NodeSpace.Screen, visual ) );
        }
    }

    /// <summary>A problem has a warning bar beside its message, the height of the message's room; a finding has none.</summary>
    private void LayMark( Rect2 message )
    {
        if ( !entry.Value.Kind.IsProblem( ) )
        {
            return;
        }

        var bar = new Rect2( message.Left, message.Top, message.Left + MarkWidth, message.Bottom );
        var visual = new WidgetVisual( WidgetKinds.NoticeMark, "" );
        _nodes.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Mark, 0 ), bar, NodeSpace.Screen, visual ) );
    }

    /// <summary>Lays out the heading and details, with a separate disclosure row for screen questions.</summary>
    private void LayMessage( Rect2 bounds )
    {
        if ( IsQuestion )
        {
            var top = MathF.Max( bounds.Top, bounds.Bottom - QuestionDisclosureHeight );
            LayLine( new( bounds.Left, top, bounds.Right, bounds.Bottom ), WidgetKinds.NoticeDetail, app.UiText.Capture.QuestionOriginalPixels, 2 );
            bounds = new( bounds.Left, bounds.Top, bounds.Right, top );
        }

        var (heading, detail) = Lines;
        if ( detail.Length == 0 )
        {
            LayLine( bounds, WidgetKinds.NoticeHeading, heading, 0 );

            return;
        }

        var middle = (bounds.Top + bounds.Bottom) / 2;
        LayLine( new( bounds.Left, bounds.Top, bounds.Right, middle ), WidgetKinds.NoticeHeading, heading, 0 );
        LayLine( new( bounds.Left, middle, bounds.Right, bounds.Bottom ), WidgetKinds.NoticeDetail, detail, 1 );
    }

    private void LayLine( Rect2 bounds, string kind, string text, int index )
    {
        var visual = new WidgetVisual( kind, text );
        _nodes.Add( new( new( NodeLayer.Overlay, Id.Value + LocalNames.Label, index ), bounds, NodeSpace.Screen, visual ) );
    }

    private DecisionRole RoleAt( int index )
    {
        if ( index == Buttons - 1 )
        {
            return DecisionRole.Secondary;
        }

        if ( entry.State is DecisionConfirming )
        {
            return index == 0 ? DecisionRole.Destructive : DecisionRole.Primary;
        }

        return entry.Value.Actions[index].Role;
    }

    private string ActionOwner( int index )
    {
        var name = LocalNames.Later;
        if ( index < Buttons - 1 )
        {
            if ( entry.State is DecisionConfirming )
            {
                name = index.ToString( System.Globalization.CultureInfo.InvariantCulture );
            }
            else
            {
                name = entry.Value.Actions[index].Name;
            }
        }

        return Id.Value + LocalNames.Separator + name;
    }

    private string Caption( int index )
    {
        var text = app.UiText.Decisions;
        if ( index == Buttons - 1 )
        {
            return entry.Value.Kind == DecisionKind.ScreenQuestion ? app.UiText.Capture.Cancel : text.Later;
        }

        if ( entry.State is DecisionConfirming )
        {
            return index == 0 ? text.Delete : text.Keep;
        }

        return entry.Value.Actions[index].Label;
    }

    public void Closed( )
    {
        _pressed = null;
        Blur( );
        board.Keep( entry );
    }

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const string Label = ":label";

    internal const string Later = "later";

    internal const string Mark = ":mark";

    internal const string Separator = ":";
}
