using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Notices;

/// <summary>History above the status band. Rows keep their job identity while the list changes, and buttons run the toast's action.</summary>
internal sealed class ActivitySurface( IActivityContext app ) : ISurface
{
    internal const string Name = "activity";

    private const float Width = 580;

    private const float Header = 36;

    private const float RowHeight = 76;

    private const int PreferredRows = 6;

    private readonly List<DisplayNode> _nodes = [];

    private readonly List<(Rect2 Bounds, ActivityEntry Entry, int Button)> _buttons = [];

    private long _version = -1;

    private long _minute = -1;

    private readonly long _openedAt = app.Clock.Timestamp;

    private string? _language;

    private long? _deadline;

    private Rect2 _arranged;

    private int _focus;

    private int _button;

    private int _scroll;

    private (OperationId Id, int Button)? _pressed;

    private readonly ScrollAccumulator _wheel = new( );

    public SurfaceId Id { get; } = new( Name );

    public int StackOrder => 45;

    public SurfaceTraits Traits => SurfaceTraits.Context | SurfaceTraits.AcceptsKeys | SurfaceTraits.DismissOnOutsidePress;

    /// <summary>While the list is open, however it opened, what it shows counts as read, and it stops counting once it closes.</summary>
    public void Opened( ) => app.Activity.SetOpen( true );

    public void Closed( ) => app.Activity.SetOpen( false );

    public bool WantsKeys => true;

    private Rect2 Bounds
    {
        get
        {
            var free = app.FreeArea;
            var width = MathF.Min( Width, free.Width );
            var rows = Math.Clamp( app.Activity.Count, 1, PreferredRows );
            var height = MathF.Min( Header + rows * RowHeight, free.Height );
            if ( app.StatusLayoutBounds is { } status )
            {
                return PickerPlacement.Place( free, new( width, height ), status ).Bounds;
            }

            return new( free.Right - width, free.Bottom - height, free.Right, free.Bottom );
        }
    }

    private int Visible => Math.Max( 1, ( int ) ((Bounds.Height - Header) / RowHeight) );

    public bool Contains( Point2 point ) => !app.ChromeHidesStatus && Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

    public long? NextDeadline( long now ) => _deadline;

    public Outcome Handle( InputEvent input )
    {
        if ( input is InteractionCanceled or KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            app.Close( Id );

            return Outcome.Consumed;
        }

        if ( input is KeyEvent { Pressed: true } key )
        {
            return Key( key );
        }

        if ( input is Scrolled scroll )
        {
            _focus = Math.Clamp( _focus - _wheel.Take( scroll ), 0, Math.Max( 0, app.Activity.Count - 1 ) );
            ReconcileFocus( );
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            Refresh( );
            var hit = _buttons.FindIndex( item => item.Bounds.Contains( button.Position ) );
            if ( button.Pressed )
            {
                _pressed = hit < 0 ? null : (_buttons[hit].Entry.Id, _buttons[hit].Button);
            }
            else
            {
                var pressed = _pressed;
                _pressed = null;
                if ( hit >= 0 && pressed == (_buttons[hit].Entry.Id, _buttons[hit].Button) )
                {
                    return app.RunActivityAction( _buttons[hit].Entry, _buttons[hit].Button );
                }
            }
        }

        return Outcome.Consumed;
    }

    private Outcome Key( KeyEvent key )
    {
        var history = app.Activity;
        if ( history.Count == 0 )
        {
            return Outcome.Consumed;
        }

        _focus = Math.Min( _focus, history.Count - 1 );
        if ( key.Key is KeyCode.Enter or KeyCode.Space )
        {
            return app.RunActivityAction( history[_focus], _button );
        }

        if ( key.Key is KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.Tab )
        {
            var backwards = key.Key == KeyCode.ArrowUp || key.Mods.HasFlag( Modifiers.Shift );
            if ( key.Key == KeyCode.Tab && history[_focus].Second is not null && _button == (backwards ? 1 : 0) )
            {
                _button = backwards ? 0 : 1;
            }
            else
            {
                _focus = Math.Clamp( _focus + (backwards ? -1 : 1), 0, history.Count - 1 );
                _button = backwards && history[_focus].Second is not null ? 1 : 0;
            }

            ReconcileFocus( );
        }

        return Outcome.Consumed;
    }

    private void ReconcileFocus( )
    {
        _scroll = Math.Clamp( _scroll, Math.Max( 0, _focus - Visible + 1 ), _focus );
        _version = -1;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( app.ChromeHidesStatus )
        {
            return;
        }

        Refresh( );
        foreach ( var node in _nodes )
        {
            builder.Add( node );
        }
    }

    private void Refresh( )
    {
        var history = app.Activity;
        var bounds = Bounds;
        var minute = ( long ) app.Clock.Elapsed( _openedAt, app.Clock.Timestamp ).TotalMinutes;
        if ( _version == history.Version && _minute == minute && _arranged == bounds && _language == app.UiText.Language )
        {
            return;
        }

        _deadline = app.Clock.After( TimeSpan.FromMinutes( 1 ) );
        _version = history.Version;
        _minute = minute;
        _language = app.UiText.Language;
        _arranged = bounds;
        _nodes.Clear( );
        _buttons.Clear( );
        Add( Name, 0, bounds, new( WidgetKind.Panel, "" ) );
        var text = app.UiText.Activity;
        Add( LocalNames.Title, 0, new( bounds.Left, bounds.Top, bounds.Right, bounds.Top + Header ), new( WidgetKind.PanelHeader, text.Title ) );
        if ( history.Count == 0 )
        {
            Add( LocalNames.Row, 0, new( bounds.Left, bounds.Top + Header, bounds.Right, bounds.Bottom ), new( WidgetKind.Hint, text.Empty ) );

            return;
        }

        for ( var index = _scroll; index < Math.Min( history.Count, _scroll + Visible ); index++ )
        {
            AddRow( history[index], index, bounds, text );
        }
    }

    private void AddRow( ActivityEntry entry, int index, Rect2 bounds, ActivityText text )
    {
        var top = bounds.Top + Header + (index - _scroll) * RowHeight;
        var row = new Rect2( bounds.Left, top, bounds.Right, MathF.Min( bounds.Bottom, top + RowHeight ) );
        var minutes = ( int ) app.Clock.Elapsed( entry.EndTick ?? entry.StartTick, app.Clock.Timestamp ).TotalMinutes;
        var time = minutes <= 0 ? text.Now : text.Minutes( minutes );
        var detail = text.State( entry.State ) + StatusVisual.Separator + time;
        if ( entry.Total > 0 )
        {
            detail += StatusVisual.Separator + text.Progress( entry.Done, entry.Total );
        }

        if ( entry.Reason is { Length: > 0 } reason )
        {
            detail += StatusVisual.Separator + reason;
        }

        var caption = new Rect2( row.Left, row.Top, row.Right, row.Top + LocalNames.CaptionHeight );
        Add( LocalNames.Row, index, caption, new( WidgetKind.Command, entry.Name, Focused: index == _focus ) );
        var description = new Rect2( row.Left, caption.Bottom, row.Right, caption.Bottom + LocalNames.DetailHeight );
        Add( LocalNames.Detail, index, description, new( WidgetKind.Hint, detail ) );
        var buttons = new Rect2( row.Left + LocalNames.Inset, description.Bottom, row.Right - LocalNames.Inset, row.Bottom - LocalNames.Inset );
        if ( entry.First is { } first )
        {
            AddButton( entry, 0, first.Name, first.Label, buttons, index );
        }
        else if ( entry is { State: ActivityState.Failed, RetryCommand: not null } )
        {
            AddButton( entry, 0, LocalNames.Retry, text.Retry, buttons, index );
        }

        if ( entry.Second is { } second )
        {
            AddButton( entry, 1, second.Name, second.Label, buttons, index );
        }
    }

    private void AddButton( ActivityEntry entry, int button, string name, string label, Rect2 band, int index )
    {
        var width = band.Width / 2;
        var bounds = new Rect2( band.Left + button * width, band.Top, band.Left + (button + 1) * width, band.Bottom );
        _buttons.Add( (bounds, entry, button) );
        Add( Name + ":" + name, index, bounds,
            new( WidgetKind.Button, label, Focused: index == _focus && button == _button ) { Look = WidgetLook.Action } );
    }

    private void Add( string owner, int index, Rect2 bounds, WidgetVisual visual ) =>
        _nodes.Add( new( new( NodeLayer.Overlay, owner, index ), bounds, NodeSpace.Screen, visual ) );
}

file static class LocalNames
{
    internal const float Inset = 8;

    internal const float CaptionHeight = 26;

    internal const float DetailHeight = 20;

    internal const string Detail = "activity:detail";

    internal const string Title = "activity:title";

    internal const string Row = "activity:row";

    internal const string Retry = "retry";
}
