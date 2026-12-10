using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class ContextMenuSurface
{
    private bool Available( MenuEntry entry ) => entry.Actionable &&
                                                 (entry.Command is not { } name ||
                                                  _app.Availability( name, entry.Value )
                                                      .Available);

    public bool Contains( Point2 point ) => _root.Bounds.Contains( point ) || _sub?.Bounds.Contains( point ) == true;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        Contains( point ) ? button == MouseButton.Left ? Claim.Capture : Claim.Consume : Claim.None;

    private void Layout( )
    {
        _lastSize = _app.Size;
        _lastFree = _app.FreeArea;
        var free = _lastFree;
        var width = MathF.Min( _custom?.Width ?? Width, MathF.Max( 0, free.Width ) );
        var height = MathF.Min( _root.RowsHeight( MathF.Max( 0, free.Height - Header - Footer ) ) + Header + Footer, free.Height );
        var x = Math.Clamp( _anchor.X + 2, free.Left, free.Right - width );
        var y = Math.Clamp( _anchor.Y + 2, free.Top, free.Bottom - height );
        _root.Place( new( x, y, x + width, y + height ) );
        if ( _open is not null )
        {
            PlaceSubmenu( );
        }
    }

    /// <summary>
    /// Places the open submenu beside the menu, on the right when it fits and else on the left, its first row level with the row that
    /// opened it. With room on neither side it keeps to the right edge of the free area, covering the menu's summaries before its labels,
    /// and starts with a Back row when it leaves less than <see cref="Uncovered"/> of the menu.
    /// </summary>
    private void PlaceSubmenu( )
    {
        var free = _lastFree;
        var root = _root.Bounds;
        var width = MathF.Min( _custom?.Width ?? Width, MathF.Max( 0, free.Width ) );
        var x = root.Right + Gap + width <= free.Right ? root.Right + Gap : root.Left - Gap - width >= free.Left ? root.Left - Gap - width : free.Right - width;
        var covered = MathF.Max( 0, MathF.Min( root.Right, x + width ) - MathF.Max( root.Left, x ) );
        var covers = root.Width - covered < Uncovered;
        if ( _sub is null || covers != _covers )
        {
            // A press on a row of the submenu before could otherwise end on another row in its place.
            _pressed = _pressed is { Sub: true } ? null : _pressed;
            var focus = _sub?.Focus + (covers ? 1 : -1);
            _covers = covers;
            var rows = _custom?.Submenu ?? MenuEntries.For( _open!, _app.UiText.Menus, _app.Session.Document, _subject, _app.BoardDefinitions );
            IReadOnlyList<MenuEntry> entries = covers ? [new( _app.UiText.ContextMenu.Back, Pane: Parent( _open! ) ) { Back = true }, .. rows] : rows;

            // Covering the menu, the submenu also covers its footer, so it carries one of its own.
            _sub = new( entries, Padding, covers ? Footer : Padding, Available ) { Focus = Math.Max( 0, focus ?? 0 ) };
        }

        var height = MathF.Min( _sub.RowsHeight( MathF.Max( 0, free.Height - _sub.Header - _sub.Footer ) ) + _sub.Header + _sub.Footer, free.Height );
        var y = Math.Clamp( _root.RowBounds( _parent )
                                .Top -
                            Padding, free.Top, free.Bottom - height );

        _sub.Place( new( x, y, x + width, y + height ) );
    }

    /// <summary>Opens a pane's submenu on its chosen row, such as the current tool, or else its first; <paramref name="focus"/> moves into it.</summary>
    private void Open( string pane, bool focus, string? from = null )
    {
        KeyboardFocusVersion++;
        _pending = null;
        _open = pane;
        var parent = Parent( pane ) == TokenNames.Root ? pane : Parent( pane );
        _parent = Math.Max( 0, _root
            .Entries.ToList( )
            .FindIndex( entry => entry.Pane == parent ) );

        _sub = null;
        PlaceSubmenu( );
        var sub = _sub!;
        var first = Enumerable
            .Range( 0, sub.Count )
            .Where( row => sub.Available( row ) && !sub.Entries[row].Back )
            .ToArray( );

        sub.Focus = first.FirstOrDefault( row => from is not null ? sub.Entries[row].Pane == from : Chosen( sub.Entries[row] ), first.FirstOrDefault( ) );
        sub.EnsureVisible( );
        _inSub = focus;
        if ( focus )
        {
            _root.Focus = _parent;
            _root.EnsureVisible( );
        }
    }

    /// <summary>Goes back a step: from a pane one further in to the submenu it opened from, on the row that opened it, or else to the menu.</summary>
    private void Back( )
    {
        if ( _open is { } open && Parent( open ) is var parent && parent != TokenNames.Root )
        {
            Open( parent, focus: true, from: open );

            return;
        }

        CloseSubmenu( refocus: true );
    }

    /// <summary>The pane a submenu opens from: in the canvas menu, as the menu entries say; in a menu of one pane's rows, that menu.</summary>
    private string Parent( string pane ) => _rootPane == TokenNames.Root && _custom is null ? MenuEntries.Parent( pane ) : "root";

    /// <summary>Closes the submenu; from the keyboard, the current row goes back to the row that opened it.</summary>
    private void CloseSubmenu( bool refocus )
    {
        KeyboardFocusVersion++;
        _pending = null;
        _pressed = _pressed is { Sub: true } ? null : _pressed;
        _open = null;
        _sub = null;
        _inSub = false;
        if ( refocus )
        {
            _root.Focus = _parent;
            _root.EnsureVisible( );
        }
    }

    public Outcome Handle( InputEvent input )
    {
        Reflow( );

        return input switch
        {
            Tick tick => Rest( tick.Timestamp ),
            InteractionCanceled => Close( ),
            KeyEvent { Pressed: true } key => Key( key ),
            PointerMoved motion => Move( motion.Position ),
            PointerLeft => Leave( ),
            Scrolled scroll => Wheel( scroll ),
            PointerButton { Button: MouseButton.Left } button => Button( button ),
            _ => Outcome.Ignored
        };
    }

    private Outcome Close( )
    {
        _app.Close( Id );

        return Outcome.Consumed;
    }

    /// <summary>The pointer left the menu: no row is under it, and nothing waits for it to rest.</summary>
    private Outcome Leave( )
    {
        _pending = null;
        _last = null;
        _root.Hover = null;
        _sub?.Hover = null;

        return Outcome.Consumed;
    }

    /// <summary>Moves the current row between the menu and the submenu; a held key then starts over in the panel that has it.</summary>
    private void Enter( bool sub )
    {
        if ( _inSub != sub )
        {
            _inSub = sub;
            KeyboardFocusVersion++;
        }
    }

    /// <summary>The pointer has rested on a row long enough: its submenu opens, or the open one closes.</summary>
    private Outcome Rest( long now )
    {
        if ( _pending is not { } pending || now < pending.Due )
        {
            return Outcome.Ignored;
        }

        if ( pending.Pane is { } pane )
        {
            Open( pane, focus: false );
        }
        else
        {
            CloseSubmenu( refocus: false );
        }

        return Outcome.Consumed;
    }

    private Outcome Key( KeyEvent key )
    {
        _keyboard = true;
        _pending = null;
        if ( key.Key is KeyCode.Escape or KeyCode.ArrowLeft && _sub is not null )
        {
            Back( );

            return Outcome.Consumed;
        }

        if ( key.Key == KeyCode.Escape )
        {
            return Close( );
        }

        // Right opens a pane row, in the menu or one further in from a submenu.
        var opensPane = Current.Focus < Current.Count && Current.Entries[Current.Focus] is { Pane: not null, Back: false };
        if ( key.Key is KeyCode.Enter or KeyCode.Space || key.Key == KeyCode.ArrowRight && (!_inSub || opensPane) )
        {
            return Choose( _inSub, Current.Focus );
        }

        if ( !Current.Navigate( key ) )
        {
            return Outcome.Ignored;
        }

        // A submenu stays level with the row that opened it as the menu scrolls.
        if ( !_inSub && _open is not null )
        {
            PlaceSubmenu( );
        }

        return Outcome.Consumed;
    }

    /// <summary>The pointer moves the current row of the panel it is over, so a panel never shows a hovered row and a focused row at once.</summary>
    private Outcome Move( Point2 point )
    {
        _keyboard = false;
        var from = _last;
        _last = point;
        if ( _sub is { } sub && sub.Bounds.Contains( point ) )
        {
            _pending = null;
            _root.Hover = null;
            sub.Hover = sub.RowAt( point );
            if ( sub.Hover is { } row && sub.Available( row ) )
            {
                sub.Focus = row;
                Enter( sub: true );
            }

            return Outcome.Consumed;
        }

        _sub?.Hover = null;
        _root.Hover = _root.RowAt( point );
        if ( _root.Hover is { } hovered && _root.Available( hovered ) )
        {
            _root.Focus = hovered;
            Enter( sub: false );
        }

        Aim( from, point );

        return Outcome.Consumed;
    }

    /// <summary>
    /// On the menu, a pane row asks for its submenu and any other row for the open one to close, once the pointer has rested there for
    /// 200 ms. A move toward the open submenu puts that off, so that a path to it across other rows keeps it open.
    /// </summary>
    private void Aim( Point2? from, Point2 point )
    {
        if ( !_root.Bounds.Contains( point ) )
        {
            _pending = null;

            return;
        }

        var pane = _root.Hover is { } row ? _root.Entries[row].Pane : null;
        if ( pane == _open )
        {
            _pending = null;

            return;
        }

        if ( _pending is not { } pending || pending.Pane != pane || from is { } start && Toward( start, point ) )
        {
            _pending = (pane, _app.Clock.After( RestDelay ));
        }
    }

    /// <summary>Whether a move heads into the open submenu: it ends inside the triangle from where it began to the submenu's near edge.</summary>
    private bool Toward( Point2 from, Point2 to )
    {
        if ( _sub is not { } sub || from == to )
        {
            return false;
        }

        var edge = sub.Bounds.Left >= _root.Bounds.Center.X ? sub.Bounds.Left : sub.Bounds.Right;
        var a = Side( to, from, new( edge, sub.Bounds.Top ) );
        var b = Side( to, new( edge, sub.Bounds.Top ), new( edge, sub.Bounds.Bottom ) );
        var c = Side( to, new( edge, sub.Bounds.Bottom ), from );

        return !((a < 0 || b < 0 || c < 0) && (a > 0 || b > 0 || c > 0));
    }

    private static float Side( Point2 point, Point2 start, Point2 end ) =>
        (point.X - end.X) * (start.Y - end.Y) - (start.X - end.X) * (point.Y - end.Y);

    private Outcome Wheel( Scrolled scroll )
    {
        var sub = _sub is { } open && open.Bounds.Contains( scroll.Position );
        _pending = null;
        if ( (sub ? _sub! : _root).Wheel( scroll ) )
        {
            KeyboardFocusVersion++;
        }

        // The submenu stays level with the row that opened it.
        if ( !sub && _open is not null )
        {
            PlaceSubmenu( );
        }

        return Outcome.Consumed;
    }

    private Outcome Button( PointerButton button )
    {
        var hit = Hit( button.Position );
        if ( button.Pressed )
        {
            _pressed = hit;
            if ( hit is { } press )
            {
                KeyboardFocusVersion++;
                (press.Sub ? _sub! : _root).Focus = press.Row;
                _inSub = press.Sub;
            }

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = null;

        return hit is { } released && released == pressed ? Choose( released.Sub, released.Row ) : Outcome.Consumed;
    }

    /// <summary>The actionable row under a point: the submenu's, which lies over the menu, or the menu's.</summary>
    private (bool Sub, int Row)? Hit( Point2 point )
    {
        if ( _sub is { } sub && sub.Bounds.Contains( point ) )
        {
            return sub.RowAt( point ) is { } row ? (true, row) : null;
        }

        return _root.RowAt( point ) is { } menu ? (false, menu) : null;
    }

    /// <summary>A pane row opens its submenu and moves into it, the Back row closes it, and a command runs and closes the menu.</summary>
    private Outcome Choose( bool sub, int row )
    {
        var column = sub ? _sub! : _root;
        if ( row < 0 || row >= column.Count || !column.Available( row ) )
        {
            return Outcome.Consumed;
        }

        var entry = column.Entries[row];
        if ( entry.Back )
        {
            Back( );
        }
        else if ( entry.Pane is { } pane && pane == _open )
        {
            KeyboardFocusVersion++;
            _pending = null;
            _inSub = true;
        }
        else if ( entry.Pane is { } other )
        {
            Open( other, focus: true );
        }
        else if ( entry.Command is { } command )
        {
            _app.Close( Id );
            var radio = command.StartsWith( ProtocolNames.Enter, StringComparison.Ordinal ) ||
                        command.StartsWith( ProtocolNames.ProtocolNamesToolbarLayout, StringComparison.Ordinal ) ||
                        command is CommandNames.ReturnToTransparent
                            or CommandNames.ToggleWhiteboard
                            or CommandNames.ToggleBlackboard
                            or CommandNames.SwitchBoard;

            return radio && Chosen( entry ) ? Outcome.Consumed : _app.Execute( command, _anchor, value: entry.Value );
        }

        return Outcome.Consumed;
    }
}
