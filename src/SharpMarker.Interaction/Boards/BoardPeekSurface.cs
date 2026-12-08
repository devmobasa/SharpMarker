using System.Collections.Immutable;
using SharpMarker.Interaction.Localization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// Peek at boards (F3 held): a strip of pictures of every board's pages slides in from the top of the output, over the canvas and the chrome,
/// moving neither. While it shows, the pointer or the arrows choose a page, and letting the key go shows it; with nothing chosen, nothing
/// changes. A tap, let go before the strip shows, opens the boards and pages panel as F3 always has. Down, the panel's keys, Enter with nothing
/// chosen or the footer's link continue into that panel, on the page chosen. Opened without a key held, as from the palette, the strip stays
/// until a click or Enter shows a page, or Escape or a press outside closes it, and its key pressed again continues into the panel.
/// </summary>
internal sealed partial class BoardPeekSurface : ILocalizedCommandRefusal
{
    internal Point2 MotionOrigin => Layout.Bounds.Center;

    internal static readonly SurfaceId SurfaceId = new( SurfaceNames.Peek );

    internal const string Command = "peek_boards";

    /// <summary>How long the key is held before the strip shows; a key let go sooner is a tap.</summary>
    internal static readonly TimeSpan HoldDelay = TimeSpan.FromMilliseconds( 250 );

    /// <summary>How long the strip takes to slide in, easing out.</summary>
    internal const double SlideMs = 180;

    private const string Panel = "toggle_scene_list";

    private readonly IBoardPeekContext _app;

    /// <summary>The key whose release ends the peek, or none when the strip was opened without one held.</summary>
    private readonly KeyCode? _key;

    /// <summary>When the key went down, from which the hold is timed.</summary>
    private readonly long _opened;

    private readonly ScrollAccumulator _wheel = new( );

    /// <summary>The strip's slide, from when it began to show; none while the key is held for less than <see cref="HoldDelay"/>.</summary>
    private FrameSchedule? _slide;

    /// <summary>The strip appeared at rest, or snapped there, with reduced motion; it stays at rest if motion comes back.</summary>
    private bool _snapped;

    private Document? _listed;

    private ImmutableArray<PeekItem> _items = [];

    /// <summary>Each card's page, or none for a board without pages.</summary>
    private ImmutableArray<Scene?> _scenes = [];

    /// <summary>Each card's board.</summary>
    private ImmutableArray<BoardId> _boards = [];

    private BoardPeekLayout? _layout;

    private Size2 _layoutSize;

    /// <summary>The first card the row is scrolled to.</summary>
    private int _first;

    /// <summary>The card chosen, kept by its page, or by its board for a board with no pages, as the session changes under it.</summary>
    private PeekItem? _chosen;

    /// <summary>The pointer chose the card, so the pointer leaving the strip chooses none again.</summary>
    private bool _pointerChose;

    /// <summary>The card a press went down on, by its page or board.</summary>
    private PeekItem? _pressedItem;

    /// <summary>A press went down on the footer's link.</summary>
    private bool _pressedLink;

    /// <summary>The pointer is on the footer's link.</summary>
    private bool _hoverLink;

    /// <summary>A page of the strip, or a board without pages, which shows a card of its own.</summary>
    internal readonly record struct PeekItem( BoardId Board, SceneId? Page );

    internal BoardPeekSurface( IBoardPeekContext app, KeyCode? key )
    {
        _app = app;
        _key = key;
        _opened = app.Clock.Timestamp;
        Refresh( );
        if ( key is null )
        {
            BeginShowing( _opened );
        }
    }

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.DismissOnOutsidePress | SurfaceTraits.Context;

    public int StackOrder => 31;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Boards.CloseTheBoardPeekFirst;

    public Outcome? HandleCommand( string name ) => name is Command or Panel ? Continue( ) : null;

    /// <summary>The strip is showing, or sliding in; before then the key is only being held.</summary>
    internal bool Showing => _slide is not null;

    private BoardPeekLayout Layout => _layout!;

    /// <summary>How far down the strip has slid, from 0 above the output to 1 at rest; at rest at once with reduced motion.</summary>
    private float Slid( long now )
    {
        if ( _slide is not { } slide )
        {
            return 0;
        }

        if ( _snapped || _app.MotionReduced )
        {
            return 1;
        }

        var progress = Math.Clamp( slide.Elapsed( now ) / SlideMs, 0, 1 );

        return 1 - MathF.Pow( 1 - ( float ) progress, 3 );
    }

    /// <summary>How far the strip is drawn above where it rests, while it slides in.</summary>
    private float Lift => (1 - Slid( _app.Clock.Timestamp )) * (Layout.Bounds.Bottom + 1);

    private Rect2 Drawn( Rect2 bounds )
    {
        var lift = Lift;

        return lift == 0 ? bounds : new( bounds.Left, bounds.Top - lift, bounds.Right, bounds.Bottom - lift );
    }

    public bool Contains( Point2 point ) => Showing &&
                                            Drawn( Layout.Bounds )
                                                .Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        Contains( point ) ? button == MouseButton.Left ? Claim.Capture : Claim.Consume : Claim.None;

    public Outcome Handle( InputEvent input )
    {
        Refresh( );
        if ( KeyLost( input ) || input is FocusChanged { Keyboard: true, Gained: false } )
        {
            // The key's release may never come: the peek ends, changing nothing.
            return Close( );
        }

        switch ( input )
        {
            case Tick tick:
                return Tick( tick.Timestamp );
            case KeyEvent key:
                return Key( key );
            case PointerMoved motion:
                return Point( motion.Position );
            case PointerLeft:
                return Leave( );
            case PointerButton { Button: MouseButton.Left } button:
                return Button( button );
            case Scrolled scroll:
                return Wheel( scroll );
            case InteractionCanceled:
                _pressedItem = null;
                _pressedLink = false;

                return Outcome.Consumed;
            default:
                return Outcome.Ignored;
        }
    }

    /// <summary>
    /// The key holding the peek is no longer down, though its release has not come here: held keys were forgotten, as when the keyboard or the
    /// pointer leaves the overlay. Neither a tap nor a choice is assumed.
    /// </summary>
    private bool KeyLost( InputEvent input ) =>
        _key is { } key && !_app.KeyHeld( key ) && !(input is KeyEvent { Pressed: false } released && released.Key == key);

    /// <summary>The strip shows once the key has been held long enough, and slides in on frames due from then.</summary>
    private Outcome Tick( long now )
    {
        if ( !Showing && now >= _app.Clock.After( _opened, HoldDelay ) )
        {
            BeginShowing( now );

            return Outcome.Consumed;
        }

        if ( _slide is { } slide && slide.Reached( now ) )
        {
            var elapsed = slide.Elapsed( now );
            _snapped |= _app.MotionReduced;
            slide.WakeAt( elapsed < SlideMs && !_snapped ? FrameSchedule.NextFrame( elapsed, SlideMs ) : null );

            return Outcome.Consumed;
        }

        return Outcome.Ignored;
    }

    private void BeginShowing( long now )
    {
        _slide = new( _app.Clock, now, FrameSchedule.FrameMs );
        _snapped = _app.MotionReduced;
    }

    /// <summary>The hold, then the slide's frames; at once when the key holding the peek has been forgotten, so that it ends however idle.</summary>
    public long? NextDeadline( long now )
    {
        if ( _key is { } key && !_app.KeyHeld( key ) )
        {
            return now;
        }

        if ( !Showing )
        {
            return _app.Clock.After( _opened, HoldDelay );
        }

        return _slide!.Due;
    }

    /// <summary>
    /// Lists the cards again when the session changed, keeping the card chosen by its page or board, or choosing none when it has gone, and lays
    /// the strip out for the output.
    /// </summary>
    private void Refresh( )
    {
        var document = _app.Document;
        if ( !ReferenceEquals( document, _listed ) )
        {
            _listed = document;
            var items = ImmutableArray.CreateBuilder<PeekItem>( );
            var scenes = ImmutableArray.CreateBuilder<Scene?>( );
            foreach ( var board in document.ListedBoards( ) )
            {
                Scene?[] pages = [.. document.PagesOf( board.Id )];
                pages = pages.Length > 0 ? pages : [null];
                items.AddRange( pages.Select( page => new PeekItem( board.Id, page?.Id ) ) );
                scenes.AddRange( pages );
            }

            _items = items.ToImmutable( );
            _scenes = scenes.ToImmutable( );
            _boards = [.. _items.Select( item => item.Board )];
            _layout = null;
            if ( _chosen is { } chosen && !_items.Contains( chosen ) )
            {
                _chosen = null;
            }
        }

        if ( _layout is null || _layoutSize != _app.Size )
        {
            _layoutSize = _app.Size;
            _layout = BoardPeekLayout.For( _layoutSize, _boards );
            _first = Layout.Reveal( _boards, _first, Focus );
        }
    }

    /// <summary>The page shown, as a card of the strip.</summary>
    private int Shown => Math.Max( 0, _items.IndexOf( new( _app.Scene.Board, _app.Scene.Id ) ) );

    private int? Chosen => _chosen is { } chosen ? _items.IndexOf( chosen ) is var index && index >= 0 ? index : null : null;

    /// <summary>The card the row keeps in view: the one chosen, else the page shown.</summary>
    private int Focus => Chosen ?? Shown;

    private void Choose( int? item, bool pointer = false )
    {
        _chosen = item is { } index and >= 0 && index < _items.Length ? _items[index] : null;
        _pointerChose = pointer && _chosen is not null;
        if ( !pointer )
        {
            _first = Layout.Reveal( _boards, _first, Focus );
        }
    }

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == _key )
        {
            // The key that holds the strip repeats while held; pressed again, its release was missed, which continues as a second press does.
            return !key.Pressed ? Release( key.Timestamp ) : key.Repeat ? Outcome.Consumed : Continue( );
        }

        if ( !key.Pressed )
        {
            return Outcome.Consumed;
        }

        if ( !key.Repeat &&
             _app
                 .Commands.Matches( key )
                 .Any( command => command.Name is Command or Panel ) )
        {
            return Continue( );
        }

        return key.Key switch
        {
            KeyCode.Escape => key.Repeat ? Outcome.Consumed : Close( ),
            KeyCode.ArrowDown => key.Repeat ? Outcome.Consumed : Continue( ),
            KeyCode.Enter => key.Repeat ? Outcome.Consumed : Chosen is { } chosen ? Show( chosen ) : Continue( ),
            _ => Move( key )
        };
    }

    /// <summary>Left and Right choose the card beside, Tab and Shift+Tab the next or previous board's first, and Home and End the ends.</summary>
    private Outcome Move( KeyEvent key )
    {
        if ( _items.IsEmpty )
        {
            return Outcome.Consumed;
        }

        var focus = Focus;
        int? target = key.Key switch
        {
            KeyCode.ArrowLeft => focus - 1,
            KeyCode.ArrowRight => focus + 1,
            KeyCode.Home => 0,
            KeyCode.End => _items.Length - 1,
            KeyCode.Tab when key.Mods.HasFlag( Modifiers.Shift ) => BoardStart( BoardStart( focus ) - 1 ),
            KeyCode.Tab => NextBoard( focus ),
            _ => null
        };

        if ( target is not { } moved )
        {
            return Outcome.Consumed;
        }

        // A key that chooses shows the strip at once, held or not.
        if ( !Showing )
        {
            BeginShowing( key.Timestamp );
        }

        Choose( Math.Clamp( moved, 0, _items.Length - 1 ) );

        return Outcome.Consumed;
    }

    /// <summary>The first card of the board that <paramref name="item"/> is on.</summary>
    private int BoardStart( int item )
    {
        item = Math.Max( 0, item );
        while ( item > 0 && _boards[item - 1] == _boards[item] )
        {
            item--;
        }

        return item;
    }

    /// <summary>The first card of the board after the one <paramref name="item"/> is on, or the last card.</summary>
    private int NextBoard( int item )
    {
        var next = item;
        while ( next < _items.Length && _boards[next] == _boards[item] )
        {
            next++;
        }

        return Math.Min( next, _items.Length - 1 );
    }

    /// <summary>
    /// The key is let go: within the hold time, before the strip showed, it was a tap, which opens the boards and pages panel; after it, the card
    /// chosen shows, and with none chosen nothing changes, even if no tick has shown the strip yet.
    /// </summary>
    private Outcome Release( long now )
    {
        if ( !Showing && now < _app.Clock.After( _opened, HoldDelay ) )
        {
            _app.KeyUsed( Panel );

            return Continue( );
        }

        return Chosen is { } chosen ? Show( chosen ) : Close( );
    }

    /// <summary>Closes the strip and shows the page of a card, or opens a board that has no pages yet.</summary>
    private Outcome Show( int item )
    {
        var chosen = _items[item];
        Close( );

        return chosen.Page is { } page ? _app.Show( page ) : _app.Run( CommandNames.SwitchBoard, chosen.Board );
    }

    /// <summary>Closes the strip and opens the boards and pages panel on the card chosen, else on the page shown.</summary>
    private Outcome Continue( ) => _app.OpenPanel( Chosen is { } chosen ? _items[chosen] : null );

    private Outcome Close( )
    {
        _app.ClosePeek( );

        return Outcome.Consumed;
    }

    private int? Hit( Point2 point )
    {
        var cards = Layout.Cards( _boards, _first );
        var lift = Lift;
        for ( var index = 0; index < cards.Length; index++ )
        {
            var card = cards[index];
            if ( new Rect2( card.Left, card.Top - lift, card.Right, card.Bottom - lift ).Contains( point ) )
            {
                return _first + index;
            }
        }

        return Drawn( Layout.Link )
            .Contains( point )
            ? -1
            : null;
    }

    /// <summary>The pointer chooses the card it moves onto; between cards the choice stays.</summary>
    private Outcome Point( Point2 point )
    {
        var hit = Hit( point );
        if ( hit is { } item and >= 0 )
        {
            Choose( item, pointer: true );
        }

        // A drag the strip captured reports moves off it too, which take a choice back as the pointer leaving does.
        if ( !Contains( point ) )
        {
            return Leave( );
        }

        _hoverLink = hit == -1;

        return Outcome.Consumed;
    }

    /// <summary>The pointer leaving the strip takes back a choice it made, so letting go then changes nothing.</summary>
    private Outcome Leave( )
    {
        _hoverLink = false;
        if ( _pointerChose )
        {
            _chosen = null;
            _pointerChose = false;
        }

        return Outcome.Consumed;
    }

    /// <summary>A click on a card shows its page, and on the link continues into the panel.</summary>
    private Outcome Button( PointerButton button )
    {
        // A press holds its card by its page or board, so a release acts only on that same one where it is now, never on one put in its place.
        var hit = Hit( button.Position );
        PeekItem? card = hit is { } index and >= 0 ? _items[index] : null;
        if ( button.Pressed )
        {
            _pressedItem = card;
            _pressedLink = hit == -1;

            return Outcome.Consumed;
        }

        var (pressed, link) = (_pressedItem, _pressedLink);
        _pressedItem = null;
        _pressedLink = false;
        if ( link && hit == -1 )
        {
            return Continue( );
        }

        return card is not null && card == pressed ? Show( hit!.Value ) : Outcome.Consumed;
    }

    /// <summary>The wheel scrolls the row by whole cards; the card chosen stays chosen, even out of view.</summary>
    private Outcome Wheel( Scrolled scroll )
    {
        var last = Math.Max( 0, _items.Length - 1 );
        var lastFirst = Layout.Reveal( _boards, last, last );
        _first = Math.Clamp( _first - _wheel.Take( scroll ), 0, lastFirst );

        return Outcome.Consumed;
    }
}
