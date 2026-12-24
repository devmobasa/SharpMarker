using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Sessions;

/// <summary>Session controls use a narrow context and emit operations; metadata is supplied by the owner.</summary>
internal sealed class SessionPanelSurface( SessionPanelContext app ) : ILocalizedCommandRefusal
{
    private readonly ScrollAccumulator _wheel = new( );

    private int _focus;

    private int _scroll;

    private int? _pressed;

    /// <summary>Whether a key moved the current row last, which gives it the ring as well as the plate; the pointer's row has the plate alone.</summary>
    private bool _keyboard = true;

    private Rect2 Bounds
    {
        get
        {
            var free = app.FreeArea;
            var width = MathF.Min( 420, free.Width );
            var height = MathF.Min( (Count + 3) * 28, free.Height );

            return new( free.Center.X - width / 2, free.Top, free.Center.X + width / 2, free.Top + height );
        }
    }

    private int RecentCount => app.Info.Recent.IsDefault ? 0 : app.Info.Recent.Length;

    private int RecentStart => Rows.Recent + (app.Info.DamagedCopies.NeedsAttention ? 1 : 0);

    private int Count => RecentStart + RecentCount * 2;

    private int Visible => Math.Max( 1, ( int ) ((Bounds.Height - 84) / 28) );

    public SurfaceId Id { get; } = new( SurfaceNames.Sessions );

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.DismissOnOutsidePress | SurfaceTraits.Context |
                                   SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 30;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Sessions.CloseManageSessionsFirst;

    public long KeyboardFocusVersion { get; private set; }

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point )
        ? button == MouseButton.Left ? Claim.Capture : Claim.Consume
        : Claim.None;

    public void Reflow( )
    {
        _focus = Math.Clamp( _focus, 0, Count - 1 );
        if ( !Enabled( _focus ) )
        {
            var available = Enumerable
                .Range( 0, Count )
                .FirstOrDefault( Enabled, -1 );

            _focus = available < 0 ? 0 : available;
        }

        _scroll = Math.Clamp( _scroll, 0, Math.Max( 0, Count - Visible ) );
    }

    private void FocusVisibleRow( )
    {
        var visible = Enumerable
            .Range( _scroll, Math.Min( Visible, Count - _scroll ) )
            .Where( Enabled )
            .ToArray( );

        if ( visible.Length > 0 && !visible.Contains( _focus ) )
        {
            _focus = visible.MinBy( row => Math.Abs( row - _focus ) );
            KeyboardFocusVersion++;
        }
    }

    public Outcome Handle( InputEvent input )
    {
        Reflow( );
        if ( input is InteractionCanceled || input is KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            app.Close( );

            return Outcome.Consumed;
        }

        if ( input is KeyEvent { Pressed: true } key )
        {
            _keyboard = true;
            if ( key.Key is KeyCode.Enter or KeyCode.Space )
            {
                return Activate( );
            }

            if ( key.Key is KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.Tab )
            {
                var previousFocus = _focus;
                var backward = key.Key == KeyCode.ArrowUp || key.Mods.HasFlag( Modifiers.Shift );
                var direction = backward ? -1 : 1;
                for ( var next = _focus + direction; next >= 0 && next < Count; next += direction )
                {
                    if ( Enabled( next ) )
                    {
                        _focus = next;

                        break;
                    }
                }

                if ( _focus != previousFocus && _focus < _scroll )
                {
                    _scroll = _focus;
                }
                else if ( _focus != previousFocus && _focus >= _scroll + Visible )
                {
                    _scroll = _focus - Visible + 1;
                }
            }

            return Outcome.Consumed;
        }

        if ( input is Scrolled scroll )
        {
            _scroll = Math.Clamp( _scroll - _wheel.Take( scroll ), 0, Math.Max( 0, Count - Visible ) );
            FocusVisibleRow( );

            return Outcome.Consumed;
        }

        if ( input is PointerMoved motion )
        {
            MovePointer( motion.Position );

            return Outcome.Consumed;
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            var hit = RowAt( button.Position );
            if ( button.Pressed )
            {
                _pressed = hit;
                if ( hit is { } focused )
                {
                    KeyboardFocusVersion++;
                    _focus = focused;
                }

                return Outcome.Consumed;
            }

            var pressed = _pressed;
            _pressed = null;

            return hit is not null && hit == pressed ? Activate( ) : Outcome.Consumed;
        }

        return Outcome.Consumed;
    }

    /// <summary>The pointer moves the one current row, as in Help and the canvas menu, so a hovered row and a focused row never show at once.</summary>
    private void MovePointer( Point2 point )
    {
        _keyboard = false;
        if ( RowAt( point ) is { } row && Enabled( row ) )
        {
            _focus = row;
        }
    }

    /// <summary>The shown row under a point, or none.</summary>
    private int? RowAt( Point2 point )
    {
        var offset = point.Y - Bounds.Top - 56;
        var row = _scroll + ( int ) MathF.Floor( offset / 28 );

        return Contains( point ) && offset >= 0 && row < Math.Min( Count, _scroll + Visible ) ? row : null;
    }

    /// <summary>Save follows session saving; the way home is off while home is already active; the rest wait for file operations.</summary>
    private bool Enabled( int row ) => row switch
    {
        Rows.Save => app.SavingEnabled,
        Rows.Home => !app.Info.AtHome && app.Availability.Available,
        _ => app.Availability.Available
    };

    private Outcome Activate( )
    {
        if ( _focus == Rows.Save )
        {
            return app.SavingEnabled ? app.Save( ) : Outcome.Consumed;
        }

        if ( _focus == Rows.Home && app.Info.AtHome )
        {
            return Outcome.Consumed;
        }

        if ( _focus == Rows.Recent && app.Info.DamagedCopies.NeedsAttention )
        {
            return app.ReviewDamagedCopies( );
        }

        if ( _focus >= RecentStart )
        {
            var recent = app.Info.Recent[(_focus - RecentStart) / 2];

            return app.Request( (_focus - RecentStart) % 2 == 0 ? SessionFileAction.Open : SessionFileAction.ForgetRecent, recent.Token );
        }

        return app.Request( _focus switch
        {
            Rows.New => SessionFileAction.New,
            Rows.Open => SessionFileAction.Open,
            Rows.SaveAs => SessionFileAction.SaveAs,
            Rows.Sanitized => SessionFileAction.Sanitized,
            Rows.Info => SessionFileAction.Info,
            Rows.Clear => SessionFileAction.Clear,
            Rows.Home => SessionFileAction.Home,
            _ => SessionFileAction.Rename
        } );
    }

    private string Label( int row )
    {
        if ( row == Rows.Recent && app.Info.DamagedCopies.NeedsAttention )
        {
            return app.UiText.SessionActions.ReviewDamagedCopies;
        }

        return row switch
        {
            Rows.New => app.UiText.Sessions.New,
            Rows.Open => app.UiText.Sessions.Open,
            Rows.Save => app.UiText.Sessions.Save,
            Rows.SaveAs => app.UiText.Sessions.SaveAs,
            Rows.Rename => app.UiText.Sessions.Rename,
            Rows.Sanitized => app.UiText.Sessions.SaveSanitizedCopy,
            Rows.Info => app.UiText.Sessions.Info,
            Rows.Clear => app.UiText.Sessions.Clear,
            Rows.Home => HomeLabel( ),
            _ => RecentLabel( row )
        };
    }

    /// <summary>Wayscriber's wording: "Back to" the session chosen at launch, or "Default session" when the overlay started there.</summary>
    private string HomeLabel( ) => app.Info.HomeName is { } home ? app.UiText.Sessions.BackTo( home ) : app.UiText.Sessions.DefaultSession;

    private string RecentLabel( int row )
    {
        var recent = app.Info.Recent[(row - RecentStart) / 2];
        var name = recent.Missing ? app.UiText.AppNotices.RecentSessionMissing( recent.Name ) : recent.Name;

        return app.UiText.Sessions.Recent( name, (row - RecentStart) % 2 != 0 );
    }

    private readonly DisplayListBuilder _paintBuilder = new( );

    private System.Collections.Immutable.ImmutableArray<DisplayNode> _painted;

    private (SessionPanelInfo Info, Rect2 Bounds, int Scenes, int Focus, int Scroll, bool Save, Availability Availability, string Language, bool Keyboard)
        _paintKey;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var key = (app.Info, Bounds, app.SceneCount, _focus, _scroll, app.SavingEnabled, app.Availability, app.UiText.Language, _keyboard);
        if ( _painted.IsDefault || key != _paintKey )
        {
            _paintBuilder.Clear( );
            Paint( _paintBuilder );
            _painted = _paintBuilder.Build( );
            _paintKey = key;
        }

        foreach ( var node in _painted )
        {
            builder.Add( node );
        }
    }

    private void Paint( DisplayListBuilder builder )
    {
        var bounds = Bounds;
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.SessionsPanel, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKind.Panel, "" ) ) );
        Add( builder, LocalNames.Title, bounds.Top, new( WidgetKind.PanelHeader, app.UiText.Sessions.Title( app.Info.Name ) ) );
        Add( builder, LocalNames.Info, bounds.Top + 28, new( WidgetKind.Hint, Summary( ) ) );

        // The rows are Help's list rows, and the footer is the one Help, the palette and the canvas menu end in.
        for ( var row = _scroll; row < Math.Min( Count, _scroll + Visible ); row++ )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.SessionsRow, row ),
                new( bounds.Left, bounds.Top + 56 + (row - _scroll) * 28, bounds.Right, bounds.Top + 84 + (row - _scroll) * 28 ), NodeSpace.Screen,
                RowVisual( row ) ) );
        }

        Add( builder, LocalNames.Footer, bounds.Bottom - 28, new WidgetVisual( WidgetKind.Hint, Footer( ) ).AsListFooter( ) );

        ScrollIndicator.Build( builder, SurfaceNames.Sessions, new( bounds.Left, bounds.Top + 56, bounds.Right, bounds.Bottom - 28 ), _scroll, Visible, Count );
    }

    /// <summary>The current row has the plate, and the ring as well when a key moved it there.</summary>
    private WidgetVisual RowVisual( int row )
    {
        var current = row == _focus;
        var visual = new WidgetVisual( WidgetKind.Command, Label( row ), Enabled( row ), current && _keyboard ) { Hovered = current && !_keyboard };

        return visual.AsListRow( );
    }

    private string Footer( )
    {
        var fallback = RecentCount == 0 ? app.UiText.Sessions.NoRecent : app.UiText.Sessions.EscapeClose;

        return app.Info.Conflict ?? app.Availability.Text ?? fallback;
    }

    private string Summary( ) => app.UiText.Sessions.Summary( app.SceneCount, app.Info.SavedAtUtc, app.Info.AssetBytes );

    private void Add( DisplayListBuilder builder, string key, float top, WidgetVisual visual ) =>
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Sessions + key, 0 ), new( Bounds.Left, top, Bounds.Right, top + 28 ), NodeSpace.Screen, visual ) );

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const string Footer = "footer";

    internal const string Info = "info";

    internal const string Sessions = "sessions:";

    internal const string SessionsPanel = "sessions:panel";

    internal const string SessionsRow = "sessions:row";

    internal const string Title = "title";
}

/// <summary>The panel's rows, in order: the file actions, Wayscriber's Info, Clear and way home, then two rows per recent session.</summary>
file static class Rows
{
    internal const int New = 0;

    internal const int Open = 1;

    internal const int Save = 2;

    internal const int SaveAs = 3;

    internal const int Rename = 4;

    internal const int Sanitized = 5;

    internal const int Info = 6;

    internal const int Clear = 7;

    internal const int Home = 8;

    internal const int Recent = 9;
}
