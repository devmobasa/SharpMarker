using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Pickers;

/// <summary>The text-style family's modal list; it never enumerates fonts or owns rendering resources.</summary>
internal sealed class FontPickerSurface( IFontPickerContext app, Rect2? anchor, Rect2? candidates, Rect2? editedLine )
    : ILocalizedCommandRefusal, ITextFieldSurface
{
    private const float Header = 64;

    private const float RowHeight = 36;

    private const float Footer = 28;

    private const float QueryInsetX = 8;

    private const float QueryInsetY = 2;

    private readonly ScrollAccumulator _wheel = new( );

    private FontCatalog? _catalog;

    private ImmutableArray<FontFamily> _rows = [];

    private readonly SingleLineField _query = new( maximum: 128 );

    private bool _monospace;

    private bool _keyboard = true;

    private int _focus;

    private int _scroll;

    private string? _pressed;

    private Rect2 _bounds;

    private bool _upward;

    private Rect2 Band( float top, float bottom )
    {
        if ( _upward )
        {
            return new( _bounds.Left, _bounds.Bottom - bottom, _bounds.Right, _bounds.Bottom - top );
        }

        return new( _bounds.Left, _bounds.Top + top, _bounds.Right, _bounds.Top + bottom );
    }

    public SurfaceId Id { get; } = new( LocalNames.Fonts );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys |
                                   SurfaceTraits.AcceptsText |
                                   SurfaceTraits.Context |
                                   SurfaceTraits.Modal |
                                   SurfaceTraits.DismissOnOutsidePress;

    public int StackOrder => 50;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.FontPicker.CloseTheFontPickerFirst;

    public long? NextDeadline( long now ) => null;

    public long KeyboardFocusVersion { get; private set; }

    public SingleLineField? TextField => _query;

    public TextInputSnapshot? TextInput => _query.Input( QueryBounds );

    private Rect2 QueryBounds
    {
        get
        {
            var band = Band( 32, Header );

            var left = band.Left + QueryInsetX;
            var top = band.Top + QueryInsetY;

            return new( left, top, MathF.Max( left, band.Right - QueryInsetX ), MathF.Max( top, band.Bottom - QueryInsetY ) );
        }
    }

    private int Visible => Math.Max( 0, ( int ) ((_bounds.Height - Header - Footer) / RowHeight) );

    private int LastOffset => Math.Max( 0, _rows.Length - Visible );

    private void Refresh( bool queryChanged = false )
    {
        if ( queryChanged || !ReferenceEquals( _catalog, app.Fonts ) )
        {
            _catalog = app.Fonts;
            var matches = _catalog?.Filter( _query.Text, _monospace ) ?? [];
            _rows = OrderFamilies( matches );

            var currentFamily = queryChanged ? null : app.FontFamily;
            var current = currentFamily is null
                ? null
                : _rows.FirstOrDefault( family => family.Name.Equals( currentFamily, StringComparison.OrdinalIgnoreCase ) );

            _focus = current is null ? 0 : _rows.IndexOf( current );
            _scroll = 0;
            _pressed = null;
        }

        var free = app.FreeArea;
        var width = MathF.Min( 580, free.Width );
        var height = MathF.Min( Header + Footer + 10 * RowHeight, free.Height );
        var placement = PickerPlacement.Place( free, new( width, height ), anchor, candidates, editedLine );
        _bounds = placement.Bounds;
        _upward = placement.Upward;
        _focus = Math.Clamp( _focus, 0, Math.Max( 0, _rows.Length - 1 ) );
        _scroll = Math.Clamp( _scroll, Math.Max( 0, _focus - Math.Max( 1, Visible ) + 1 ), Math.Min( LastOffset, _focus ) );
    }

    private ImmutableArray<FontFamily> OrderFamilies( ImmutableArray<FontFamily> matches )
    {
        var current = matches.FirstOrDefault( family => family.Name.Equals( app.FontFamily, StringComparison.OrdinalIgnoreCase ) );
        var rows = ImmutableArray.CreateBuilder<FontFamily>( matches.Length );
        if ( current is not null )
        {
            rows.Add( current );
        }

        foreach ( var recent in app.RecentFonts )
        {
            var family = matches.FirstOrDefault( family => family.Name == recent );
            if ( family is not null && family != current )
            {
                rows.Add( family );
            }
        }

        foreach ( var family in matches )
        {
            if ( family != current && !app.RecentFonts.Contains( family.Name ) )
            {
                rows.Add( family );
            }
        }

        return rows.ToImmutable( );
    }

    public bool Contains( Point2 point )
    {
        Refresh( );

        return _bounds.Contains( point );
    }

    public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        Contains( point ) ? button == MouseButton.Left ? Claim.Capture : Claim.Consume : Claim.None;

    private int? Hit( Point2 point )
    {
        var distance = _upward ? _bounds.Bottom - point.Y : point.Y - _bounds.Top;
        var row = ( int ) MathF.Floor( (distance - Header) / RowHeight );

        return Contains( point ) && row >= 0 && row < Visible && row + _scroll < _rows.Length ? row + _scroll : null;
    }

    public Outcome Handle( InputEvent input )
    {
        Refresh( );
        if ( FieldInput.Composition( input, _query.IsComposing ) is { } typed )
        {
            return Type( typed );
        }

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
            var step = _wheel.Take( scroll ) * 3;
            _scroll = Math.Clamp( _scroll + (_upward ? step : -step), 0, LastOffset );
            _focus = _rows.IsEmpty ? 0 : Math.Clamp( _focus, _scroll, Math.Min( _rows.Length - 1, _scroll + Math.Max( 1, Visible ) - 1 ) );

            return Outcome.Consumed;
        }

        if ( input is PointerMoved motion )
        {
            if ( Hit( motion.Position ) is { } row )
            {
                _focus = row;
                _keyboard = false;
            }

            return Outcome.Consumed;
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            var row = Hit( button.Position );
            var family = row is { } index ? _rows[index].Name : null;
            if ( button.Pressed )
            {
                _pressed = family;
                KeyboardFocusVersion++;

                return Outcome.Consumed;
            }

            var pressed = _pressed;
            _pressed = null;

            return family is not null && family == pressed ? Apply( family ) : Outcome.Consumed;
        }

        return Outcome.Ignored;
    }

    private Outcome Key( KeyEvent key )
    {
        _keyboard = true;
        if ( key.Key == KeyCode.Enter )
        {
            return _rows.IsEmpty ? Outcome.Consumed : Apply( _rows[_focus].Name );
        }

        if ( key is { Key: KeyCode.Tab, Repeat: false } )
        {
            _monospace = !_monospace;
            Refresh( queryChanged: true );
        }
        else if ( key.Key is KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.PageUp or KeyCode.PageDown )
        {
            var step = key.Key is KeyCode.PageUp or KeyCode.PageDown ? Math.Max( 1, Visible ) : 1;
            var backwards = key.Key is KeyCode.ArrowUp or KeyCode.PageUp;
            _focus += backwards != _upward ? -step : step;
        }
        else if ( key.Key is KeyCode.Home or KeyCode.End )
        {
            _focus = key.Key == KeyCode.Home ? 0 : _rows.Length - 1;
        }
        else if ( FieldInput.Key( key ) is { } edit )
        {
            Type( edit );
        }

        _focus = Math.Clamp( _focus, 0, Math.Max( 0, _rows.Length - 1 ) );
        _scroll = Math.Clamp( _scroll, Math.Max( 0, _focus - Math.Max( 1, Visible ) + 1 ), Math.Min( LastOffset, _focus ) );

        return Outcome.Consumed;
    }

    private Outcome Type( FieldEdit edit )
    {
        if ( _query.Apply( edit ) )
        {
            Refresh( queryChanged: true );
        }

        return Outcome.Consumed;
    }

    private Outcome Apply( string family )
    {
        if ( !app.Availability( CommandNames.SetFontFamily, family )
                .Available )
        {
            return app.ChooseFont( family );
        }

        app.Close( Id );

        return app.ChooseFont( family );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        Refresh( );
        Add( "panel", 0, _bounds, new WidgetVisual( WidgetKinds.Panel, "" ) );
        var detail = _monospace ? app.UiText.FontPicker.Monospace : app.UiText.FontPicker.AllFontsRecentFirst;
        Add( "title", 0, Band( 0, 32 ),
            new WidgetVisual( WidgetKinds.PanelHeader, app.UiText.FontPicker.FontPicker ) { Detail = detail } );

        Add( "query", 0, QueryBounds, _query.Visual( app.UiText.FontPicker.SearchInstalledFamilies ) );

        var hint = _catalog is null
            ? app.UiText.FontPicker.LoadingInstalledFonts
            : _catalog.Error ?? (_rows.IsEmpty ? app.UiText.FontPicker.NoMatches : app.UiText.FontPicker.Footer);

        Add( "hint", 0, Band( _bounds.Height - Footer, _bounds.Height ), new WidgetVisual( WidgetKinds.Hint, hint ) );
        for ( var index = _scroll; index < _rows.Length && index < _scroll + Visible; index++ )
        {
            var family = _rows[index].Name;
            var top = Header + (index - _scroll) * RowHeight;
            Add( "row", index, Band( top, top + RowHeight ),
                new WidgetVisual( WidgetKinds.Command, family, Focused: index == _focus && _keyboard )
                {
                    Look = WidgetLook.Action,
                    Decoration = new FontPreviewVisual( family, app.UiText.Paint.FontSample ),
                    Hovered = index == _focus && !_keyboard,
                    Checked = family.Equals( app.FontFamily, StringComparison.OrdinalIgnoreCase ),
                    Detail = app.RecentFonts.Contains( family ) ? app.UiText.FontPicker.Recent : null
                } );
        }

        ScrollIndicator.Build( builder, LocalNames.Fonts, Band( Header, _bounds.Height - Footer ), _scroll, Visible,
            _rows.Length, LastOffset );

        void Add( string part, int index, Rect2 bounds, object visual ) => builder.Add(
            new( new( NodeLayer.Overlay, LocalNames.NodeOwnersFonts + part, index ), bounds, NodeSpace.Screen, visual ) );
    }
}

file static class LocalNames
{
    internal const string Fonts = "fonts";

    internal const string NodeOwnersFonts = "fonts:";
}
