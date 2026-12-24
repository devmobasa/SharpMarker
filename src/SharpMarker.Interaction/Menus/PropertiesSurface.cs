using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using DomainProperties = SharpMarker.Domain.DrawingPropertyNames;
using FontNames = SharpMarker.Domain.FontNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// The Properties panel: a fixed header naming the selection, then grouped rows (<see cref="PropertyRows"/>) that scroll by whole
/// rows within the free area. Rows are rebuilt only when the selection, its values or the panel's inputs change.
/// </summary>
internal sealed class PropertiesSurface : WidgetSurface<IPropertiesContext>
{
    internal const float Width = 304;

    private const float HeaderHeight = 40;

    private const float Inset = 8;

    public override int StackOrder => 20;

    public override SurfaceTraits Traits => base.Traits | SurfaceTraits.Context | SurfaceTraits.ClosesOnLanguageChange;

    public override bool WantsKeys => true;

    public override string CommandRefusal( UiText text ) => text.Properties.ClosePropertiesFirst;

    private readonly Point2 _anchor;

    private readonly ScrollAccumulator _wheel = new( );

    /// <summary>The session, selection, tools and chrome revisions the rows were built at.</summary>
    private (long Session, long Selection, long Tools, long Chrome) _content = (-1, -1, -1, -1);

    private (Size2 Size, Rect2 Free, int Scroll) _arranged = (default, default, -1);

    private ImmutableArray<Widget> _rows = [];

    private string _title = "";

    private string _detail = "";

    private int _scroll;

    private int _lastOffset;

    private float _page;

    private DisplayNode? _header;

    public PropertiesSurface( IPropertiesContext app, Point2 anchor ) : base( app, SurfaceNames.Properties, new Column( SurfaceNames.Properties, [] ), default )
    {
        _anchor = anchor;
        Refresh( );
    }

    public override void Reflow( ) => Refresh( );

    protected override IPropertyEdit? BeginEdit( string property ) => App.BeginPropertiesEdit( );

    protected override Outcome ApplySwatch( Rgba color, bool fill = false )
    {
        var edit = App.BeginPropertiesEdit( );
        edit?.Preview( fill ? DomainProperties.Fill : DomainProperties.Stroke, new PropertyValue.Color( color ) );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }

    protected override Rect2 ContentBounds( Rect2 bounds ) => new( bounds.Left + Inset, bounds.Top + HeaderHeight,
        MathF.Max( bounds.Left + Inset, bounds.Right - Inset ), MathF.Max( bounds.Top + HeaderHeight, bounds.Bottom - Inset ) );

    protected override int LastScrollOffset( Widgets.List list ) => _lastOffset;

    private void Refresh( )
    {
        var revisions = App.Revisions;
        var content = (revisions.Session, revisions.Selection, revisions.Tools, revisions.Chrome);
        if ( content != _content )
        {
            _content = content;
            var shapes = App
                .Selection.Select( id => App.Index.TryGet( id, out var shape ) ? shape : null )
                .OfType<Shape>( )
                .ToArray( );

            var rows = PropertyRows.Create( App, shapes, Width - 2 * Inset );
            _rows = rows.Rows;
            _title = rows.Title;
            _detail = rows.Detail;
            _arranged = (default, default, -1);
        }

        var free = App.FreeArea;
        if ( _arranged == (App.Viewport.Size, free, _scroll) )
        {
            return;
        }

        var width = MathF.Min( Width, free.Width );

        // The panel keeps the height of its first page of whole rows while it scrolls, so it never moves under the wheel and
        // never ends in an empty band when it opens.
        _page = Height( 0, Fit( 0, MathF.Max( 0, free.Height - HeaderHeight - Inset ) ) );
        _lastOffset = LastOffset( _page );
        _scroll = Math.Clamp( _scroll, 0, _lastOffset );
        _arranged = (App.Viewport.Size, free, _scroll);
        var visible = Fit( _scroll, _page );
        var height = MathF.Min( free.Height, HeaderHeight + _page + Inset );
        var x = Math.Clamp( _anchor.X, free.Left, MathF.Max( free.Left, free.Right - width ) );
        var y = Math.Clamp( _anchor.Y, free.Top, MathF.Max( free.Top, free.Bottom - height ) );
        Arrange( new Widgets.List( SurfaceNames.Properties, _rows, _scroll, visible ), new( x, y, x + width, y + height ) );
    }

    private float Height( int from, int count )
    {
        var total = 0f;
        for ( var row = from; row < Math.Min( _rows.Length, from + count ); row++ )
        {
            total += _rows[row].PreferredHeight ?? PanelGrid.RowHeight;
        }

        return total;
    }

    /// <summary>
    /// The number of whole rows from <paramref name="offset"/> that fit in the content height. A section header is never the
    /// last visible row, because it would name a section whose rows are hidden.
    /// </summary>
    private int Fit( int offset, float available )
    {
        var used = 0f;
        var count = 0;
        for ( var row = offset; row < _rows.Length; row++ )
        {
            used += _rows[row].PreferredHeight ?? PanelGrid.RowHeight;
            if ( used > available + 0.01f )
            {
                break;
            }

            count++;
        }

        if ( count > 1 && offset + count < _rows.Length && _rows[offset + count - 1] is SectionHeader )
        {
            count--;
        }

        return Math.Max( 1, count );
    }

    private int LastOffset( float available )
    {
        var offset = _rows.Length;
        var used = 0f;
        while ( offset > 0 && used + (_rows[offset - 1].PreferredHeight ?? PanelGrid.RowHeight) <= available + 0.01f )
        {
            used += _rows[--offset].PreferredHeight ?? PanelGrid.RowHeight;
        }

        return Math.Min( offset, Math.Max( 0, _rows.Length - 1 ) );
    }

    protected override void Reveal( Widgets.List list, int row )
    {
        if ( row < _scroll )
        {
            _scroll = row;
        }

        while ( row >= _scroll + Fit( _scroll, _page ) && _scroll < _lastOffset )
        {
            _scroll++;
        }

        Refresh( );
    }

    public override Outcome Handle( InputEvent input )
    {
        Refresh( );
        if ( input is Scrolled scroll &&
             Layout.Hit( scroll.Position )
                 ?.Widget is not Slider )
        {
            _scroll = Math.Clamp( _scroll - _wheel.Take( scroll ), 0, _lastOffset );
            Refresh( );

            return Outcome.Consumed;
        }

        if ( input is KeyEvent { Pressed: true, Key: KeyCode.Escape } && !App.HasPreview )
        {
            App.Close( Id );

            return Outcome.Consumed;
        }

        return base.Handle( input );
    }

    /// <summary>Only icon buttons, segments and short commands carry a tooltip; unavailable rows explain themselves inline.</summary>
    protected override string? TooltipText( Widget widget ) =>
        widget is { Enabled: true, Hint: { } hint } && (widget.IconKey is not null || hint != widget.Label) ? hint : null;

    protected override Rect2 TooltipAnchor( string owner ) => Layout.Find( owner )
                                                                  ?.Bounds ??
                                                              ScreenBounds;

    protected override Size2 TooltipSize( string text ) =>
        new( MathF.Ceiling( App.ShapeContext.TextLayout.Layout( text, new( FontNames.Sans, 12 ), null, App.UiText.Language )
                 .Size.Width ) +
             24, 28 );

    protected override Outcome Activate( Widget widget )
    {
        var command = widget switch
        {
            ColorField field => field.Command,
            Button button => button.Command,
            Toggle toggle => toggle.Command,
            _ => null
        };

        if ( command is null )
        {
            return base.Activate( widget );
        }

        if ( command.StartsWith( LocalNames.Color, StringComparison.Ordinal ) )
        {
            var bounds = Layout.Find( widget.Id )?.Bounds;

            return App.OpenPropertyColor( command[LocalNames.Color.Length..], bounds is { } row ? SurfaceCoordinates.Scale( row, CoordinateScale ) : null );
        }

        if ( command == SharpMarker.Config.CommandNames.OpenFontPicker )
        {
            var bounds = Layout.Find( widget.Id )?.Bounds;

            return App.ActivateToolbar( command, bounds is { } row ? SurfaceCoordinates.Scale( row, CoordinateScale ) : null );
        }

        if ( command.StartsWith( ProtocolNames.PropertyChoice, StringComparison.Ordinal ) )
        {
            return App.ActivatePropertyChoice( command );
        }

        return command.StartsWith( ProtocolNames.Toolbar, StringComparison.Ordinal ) ? App.ActivateToolbar( command ) : App.Execute( command );
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        base.Build( builder, layout );
        var bounds = ScreenBounds;
        if ( bounds.IsEmpty )
        {
            return;
        }

        var header = new Rect2( bounds.Left, bounds.Top, bounds.Right, bounds.Top + HeaderHeight );
        if ( _header is null ||
             _header.Bounds != header ||
             _header.Payload is not WidgetVisual { Label: var title, Detail: var detail } ||
             title != _title ||
             detail != _detail )
        {
            _header = new( new( NodeLayer.Chrome, LocalNames.PropertiesHeader, 0 ), header, NodeSpace.Screen,
                new WidgetVisual( WidgetKind.PanelHeader, _title ) { Detail = _detail } );
        }

        builder.Add( _header );
    }
}

internal interface IPropertiesContext : IWidgetSurfaceContext, IPropertyRowsContext, IWidgetCommandCatalog, ISceneIndex, IStateRevisions,
    IPropertiesStyleEdits
{
    ImmutableArray<ShapeId> Selection { get; }

    bool HasPreview { get; }

    Rect2 FreeArea { get; }

    Outcome OpenPropertyColor( string property, Rect2? anchor = null );

    Outcome Execute( string command, Point2? anchor = null );
}

file static class LocalNames
{
    internal const string Color = "color:";

    internal const string PropertiesHeader = "properties:header";
}
