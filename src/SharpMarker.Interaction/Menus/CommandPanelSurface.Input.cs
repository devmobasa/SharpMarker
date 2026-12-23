using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface : ILocalizedCommandRefusal, ITextFieldSurface
{
    private readonly SingleLineField _search = new( maximum: 64 );

    private string Typed => _search.Text;

    private int SearchVersion => _search.Version;

    public SingleLineField? TextField => HasSearchField ? _search : null;

    /// <summary>The input method's window opens where the query field settles, rather than chasing it down as the palette lands.</summary>
    public TextInputSnapshot? TextInput => TextField?.Input( SearchTextBounds );

    private InlineTextFieldVisual SearchVisual( string placeholder ) => _search.Visual( placeholder ) with { OnSearchPlate = true };

    /// <summary>Help's title and the query, with what an input method is composing.</summary>
    private WidgetVisual HelpHeader( )
    {
        var text = _app.UiText.CommandPanel;
        if ( Quick )
        {
            return new( WidgetKinds.PanelHeader, text.QuickHelp ) { Detail = text.UsefulKeys };
        }

        return new WidgetVisual( WidgetKinds.PanelHeader, text.KeyboardHelp ) { Detail = text.TypeToFilter }.WithFilter( _search, text.Filter );
    }

    public void Dodged( Vector2 shift ) => _shift = shift;

    public bool AllowsShortcuts( KeyEvent key ) => Id.Value == SurfaceNames.Help;

    /// <summary>While Help is open, full or quick, only the commands marked for it run as shortcuts.</summary>
    public bool LimitsShortcuts => Id.Value == SurfaceNames.Help;

    public bool AllowsShortcut( CommandSpecification command ) => command.AllowWhenHelpVisible;

    public string CommandRefusal( UiText text ) => text.CommandPanel.CloseTheCommandPaletteFirst;

    public Outcome? HandleCommand( string name )
    {
        if ( Id.Value == SurfaceNames.Help )
        {
            return Outcome.Ignored;
        }

        if ( Id.Value == SurfaceNames.Palette && name == CommandNames.OpenCommandPalette )
        {
            _app.Close( Id );
            _app.KeyUsed( name );

            return Outcome.Consumed;
        }

        return null;
    }

    private bool IsListedPaletteCommand( CommandDef command ) => PaletteListing.Lists( command.Name, _app );

    private string? WaitingShortcutHint => InspectingShortcut && _activeStep?.Key is null ? _app.UiText.CommandPanel.CompositorShortcutHint : null;

    private void RefreshRows( )
    {
        _help = Id.Value == SurfaceNames.Help ? new HelpRows( _app, Quick, Typed, Bindings ).Build( ) : [];
        _rows = Id.Value switch
        {
            SurfaceNames.Palette => [.. _app.Commands.Search( Typed, _app.IsOn )],
            SurfaceNames.Help => [.. _app.Commands.Help( )],
            _ => []
        };

        if ( Id.Value == SurfaceNames.Palette )
        {
            _rows = [.. _rows.Where( IsListedPaletteCommand )];

            _help = PaletteEntries( );
        }

        _lastSources = _app.PaletteSources;
        _lastPaletteRows = _app.PaletteRows;
        var size = LayoutSize;
        _lastSize = size;
        _lastCommands = _app.Commands;
        _lastHelpStyle = CurrentHelpStyle;
        InvalidateRows( );
        _helpVisual = CreateHelpVisual( );
        var free = FreeArea;
        _lastFree = free;
        var palette = Id.Value == SurfaceNames.Palette;
        var wide = palette || Id.Value == SurfaceNames.Help;
        var width = MathF.Min( Quick ? 420 : wide ? 560 : 320, MathF.Max( 0, free.Width - (wide ? 16 : 0) ) );
        var rows = palette ? Math.Clamp( Count, 1, _app.PaletteRows ) : Math.Max( 1, Count );
        var padding = HelpPadding( width, free.Height );
        var hint = WaitingShortcutHint;
        var height = hint is null ? PanelHeight( rows, padding, free.Height ) : MathF.Min( ShortcutHintHeight( hint, width ), free.Height );

        // Help opens top-centre and the palette a little lower, regardless of the key, button or pointer that opened them.
        var x = free.Left + MathF.Max( 0, free.Width - width ) / 2;
        var y = palette ? PaletteLanding.PanelTop( free, MathF.Max( height, PanelHeight( _app.PaletteRows, padding, free.Height ) ), size.Height ) : free.Top;
        _bounds = new( x, y, x + width, y + height );
        if ( StepCommand is not null )
        {
            _chipWidth = MeasureChip( );
        }

        _focus = Math.Clamp( _focus, 0, Math.Max( 0, Count - 1 ) );
        if ( Count > 0 && !Available( _focus ) )
        {
            var first = Enumerable
                .Range( 0, Count )
                .FirstOrDefault( Available, -1 );

            _focus = first < 0 ? 0 : first;
        }

        EnsureVisible( );
    }

    private bool Available( int index ) => !Grouped || _help[index].Command is not null || _help[index].Gesture is not null;

    /// <summary>The time since the palette opened while it is still landing, otherwise null.</summary>
    private double? LandingElapsed( long now )
    {
        if ( _landing is not { } landing )
        {
            return null;
        }

        var elapsed = landing.Elapsed( now );

        return PaletteLanding.Animating( elapsed ) ? elapsed : null;
    }

    public bool Contains( Point2 point ) => Drawn.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        Contains( point ) ? button == MouseButton.Left ? Claim.Capture : Claim.Consume : Claim.None;

    private int? HitRow( Point2 point, Rect2 drawn )
    {
        if ( IsThumbnailColumn( point, drawn ) )
        {
            return null;
        }

        var y = point.Y - drawn.Top - HelpInset - Header;
        var row = _scroll + ( int ) MathF.Floor( y / RowHeight );

        return y >= 0 && row < Count && row < _scroll + VisibleRows && drawn.Contains( point ) ? ShownRow( row ) : null;
    }

    private bool IsThumbnailColumn( Point2 point, Rect2 drawn ) =>
        FocusedThumbnail is not null && point.X >= drawn.Right - PaletteLayoutNames.ThumbnailWidth;

    public Outcome Handle( InputEvent input )
    {
        Reflow( );
        if ( input is Tick tick )
        {
            ScheduleFrame( tick.Timestamp );
            Preview( StepPreviewEvent.Ticked( tick.Timestamp ) );

            return Outcome.Ignored;
        }

        if ( HasSearchField && FieldInput.Composition( input, _search.IsComposing ) is { } typed )
        {
            return Type( typed );
        }

        if ( input is InteractionCanceled or FocusChanged { Keyboard: true, Gained: false } or KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            if ( input is KeyEvent { Repeat: true } )
            {
                return Outcome.Consumed;
            }

            if ( input is not KeyEvent || !LeaveStep( ) )
            {
                _app.Close( Id );
            }

            return Outcome.Consumed;
        }

        if ( input is KeyEvent { Pressed: true } key )
        {
            return InspectingShortcut ? InspectShortcut( key ) : ResizeKey( key ) ?? Key( key );
        }

        if ( input is PointerMoved motion )
        {
            MovePointer( motion );

            return Outcome.Consumed;
        }

        if ( input is PointerLeft )
        {
            return LeavePointer( );
        }

        if ( input is Scrolled scroll )
        {
            return TurnWheel( scroll );
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            return HandlePointerButton( button );
        }

        return Outcome.Ignored;
    }

    private Outcome Type( FieldEdit edit )
    {
        if ( _search.Apply( edit ) )
        {
            SearchAgain( );
        }

        return Outcome.Consumed;
    }

    private void SetTyped( string text, bool selected = false ) => _search.Set( text, selected );

    internal void Query( string text )
    {
        SetTyped( text );
        SearchAgain( );
    }

    private void SearchAgain( )
    {
        ClearPreview( );
        _focus = 0;
        _scroll = 0;
        RefreshRows( );
        HoldFocusedThumbnail( );
    }

    private Outcome Key( KeyEvent key )
    {
        _keyboard = true;
        if ( Id.Value == SurfaceNames.Palette && key is { Key: KeyCode.Comma, Mods: Modifiers.Ctrl } && Count > 0 )
        {
            var field = PaletteSource.Setting( StepCommand ) ?? PaletteSource.Setting( RowCommand( _focus ) );
            if ( field is not null )
            {
                _app.Close( Id );

                return _app.ShowPaletteSetting( field );
            }
        }

        if ( key is { Key: KeyCode.Backspace, Repeat: false } && Typed.Length == 0 && LeaveStep( ) )
        {
            return Outcome.Consumed;
        }

        if ( key.Key == KeyCode.Enter && ShouldHandleEnterBeforeShortcuts( key.Repeat ) )
        {
            return key.Repeat ? Outcome.Consumed : SearchThePalette( Typed );
        }

        if ( Id.Value == SurfaceNames.Help && !AcceptsHelpKey( key ) )
        {
            return Outcome.Ignored;
        }

        // The focused command's shortcut: Ctrl+Enter (or the older Ctrl+E) changes it, Ctrl+Delete takes it away and Ctrl+R gives the default
        // back, before the palette's own key, which may be configured as one of them.
        if ( Id.Value == SurfaceNames.Palette && PanelKeys.IsShortcutEditKey( key ) && Count > 0 )
        {
            return EditFocusedShortcut( key );
        }

        if ( Id.Value == SurfaceNames.Palette && IsPaletteKey( key ) )
        {
            _app.Close( Id );

            // The palette's own key closes it: the key is known, as when it opens it.
            _app.KeyUsed( CommandNames.OpenCommandPalette );

            return Outcome.Consumed;
        }

        if ( key.Key == KeyCode.Enter )
        {
            return Activate( );
        }

        var previousFocus = _focus;
        if ( !Navigate( key ) )
        {
            return Outcome.Ignored;
        }

        _focus = PanelHeadings.SkipHeading( _help, _focus, PanelKeys.IsBackwards( key ) );
        if ( _focus != previousFocus )
        {
            EnsureVisible( );
            FocusPreview( PreviewSource.Key );
        }

        return Outcome.Consumed;
    }

    /// <summary>The row drawn in a place, as <see cref="PanelHeadings.Shown"/> says for the palette; Help draws every row where it is.</summary>
    private int? ShownRow( int index ) => Id.Value == SurfaceNames.Palette ? PanelHeadings.Shown( _help, index, _scroll, _scroll + VisibleRows - 1 ) : index;

    private bool IsShownCommand( int index ) => Available( index ) && ShownRow( index ) == index;

    private Outcome EditFocusedShortcut( KeyEvent key )
    {
        // One change a press: a held key would go on to the row a change brings into its place.
        if ( key.Repeat )
        {
            return Outcome.Consumed;
        }

        // A result row, such as a board or "All N commands ›", carries a palette command whose shortcut is not the row's; Ctrl+Enter runs it.
        if ( _results.ContainsKey( _focus ) || RowCommand( _focus ) is not { } name )
        {
            return key.Key == KeyCode.Enter ? Activate( ) : Outcome.Consumed;
        }

        var command = _app.Commands.Get( name );

        return key.Key switch
        {
            KeyCode.Enter or KeyCode.E => _app.EditShortcut( command ),
            KeyCode.Delete => _app.ClearShortcut( command ),
            _ => _app.ResetShortcut( command )
        };
    }

    private bool IsPaletteKey( KeyEvent key ) => _app
        .Commands.Matches( key )
        .Any( command => command.Name == CommandNames.OpenCommandPalette );

    private bool AcceptsHelpKey( KeyEvent key )
    {
        if ( _app
            .Commands.Owners( key )
            .Any( command => command.Name is CommandNames.ToggleHelp or CommandNames.ToggleQuickHelp ) )
        {
            return false;
        }

        return PanelKeys.ScrollsHelp( key ) || !Quick && FieldInput.KeyAtEnd( key ) is not null;
    }

    private bool Navigate( KeyEvent key )
    {
        if ( PanelKeys.Row( key, _focus, VisibleRows, Count ) is { } row )
        {
            _focus = row;

            return true;
        }

        if ( !HasSearchField || FieldInput.Key( key ) is not { } edit )
        {
            return false;
        }

        Type( edit );

        return true;
    }

    private Outcome InspectShortcut( KeyEvent key )
    {
        if ( _activeStep is { Key: null } step && !key.Repeat && key.Key != KeyCode.None && !KeyChord.IsModifierKey( key.Key ) )
        {
            var chord = new KeyChord( key.Key, key.Mods );
            ChangeStep( step with { Key = chord } );
            SetTyped( _app.Commands.EffectiveBinding( chord )?.Display ?? PaletteKeyInspection.UnboundDisplay( chord ) );
            RefreshRows( );
        }
        else if ( key is { Key: KeyCode.Enter or KeyCode.E, Mods: Modifiers.Ctrl, Repeat: false } && InspectionCommand is { } command )
        {
            return _app.EditShortcut( command );
        }

        return Outcome.Consumed;
    }

    private CommandDef? InspectionCommand => _results.GetValueOrDefault( _focus )?.Value as CommandDef;

    private void EnsureVisible( )
    {
        _scroll = Math.Clamp( _scroll, 0, LastOffset );
        if ( _focus < _scroll )
        {
            _scroll = _focus;
        }

        while ( _focus >= _scroll + VisibleRows && _scroll < LastOffset )
        {
            _scroll++;
        }

        // The first row scrolled into a group lies under its heading, so the focus stays below it.
        if ( _focus == _scroll && VisibleRows > 1 && !IsShownCommand( _focus ) )
        {
            _scroll--;
        }

        PrepareVisiblePreviews( );
    }

    private bool AreRowsStale( ) => Id.Value == SurfaceNames.Palette && _lastSources != _app.PaletteSources ||
        Id.Value is SurfaceNames.Palette or SurfaceNames.Help && !ReferenceEquals( _lastCommands, _app.Commands );

    public void Reflow( )
    {
        if ( _app.MotionReduced )
        {
            _landing = null;
        }

        if ( AreRowsStale( ) )
        {
            // Refresh records the new sources and catalogue, so discard the cached choices before any layout refresh. Rows may have moved.
            var focused = Id.Value == SurfaceNames.Palette && _focus < Count ? RowCommand( _focus ) : null;
            var value = _results.GetValueOrDefault( _focus )?.Value;
            DiscardResults( );
            _hover = null;
            _pressed = null;
            RefreshRows( );
            if ( focused is not null && CommandIndex( focused, value ) is >= 0 and var row )
            {
                _focus = row;
                EnsureVisible( );
            }
        }
        else if ( IsLayoutStale( ) )
        {
            _hover = null;
            _pressed = null;
            RefreshRows( );
        }
    }
}

/// <summary>Which way a key moves through the rows, and which keys change the chosen command's shortcut.</summary>
file static class PanelKeys
{
    internal static bool IsBackwards( KeyEvent key ) =>
        key.Key is KeyCode.ArrowUp or KeyCode.PageUp or KeyCode.End || key.Key == KeyCode.Tab && key.Mods.HasFlag( Modifiers.Shift );

    /// <summary>The row a key moves to from <paramref name="focus"/>, or null for a key that moves through no rows.</summary>
    internal static int? Row( KeyEvent key, int focus, int page, int count )
    {
        var last = Math.Max( 0, count - 1 );
        var step = key.Key is KeyCode.PageDown or KeyCode.PageUp ? page : 1;

        return key.Key switch
        {
            KeyCode.Home => 0,
            KeyCode.End => last,
            KeyCode.ArrowDown or KeyCode.ArrowUp or KeyCode.Tab or KeyCode.PageDown or KeyCode.PageUp =>
                Math.Clamp( focus + (IsBackwards( key ) ? -step : step), 0, last ),
            _ => null
        };
    }

    internal static bool ScrollsHelp( KeyEvent key ) =>
        key.Key is KeyCode.Home or KeyCode.End or KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.PageUp or KeyCode.PageDown;

    internal static bool IsShortcutEditKey( KeyEvent key ) => key is { Mods: Modifiers.Ctrl, Key: KeyCode.Enter or KeyCode.E or KeyCode.Delete or KeyCode.R };
}

/// <summary>Where a landing panel draws a box: raised by the lift that is left of its landing.</summary>
internal static class PanelLift
{
    internal static Rect2 Lifted( Rect2 box, float lift ) => lift == 0 ? box : box.Translate( new( 0, -lift ) );
}
