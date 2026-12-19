using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private float Footer => Id.Value == SurfaceNames.Help ? HelpHeaderHeight : Widgets.PanelGrid.FooterHeight;

    private float ShortcutHintHeight( string hint, float width ) =>
        Header + Widgets.PanelGrid.FooterHintHeight( _app.TextLayout, hint, width, _app.UiText.Language ) + Footer;

    private Rect2 HeaderBounds => new( _bounds.Left, _bounds.Top, _bounds.Right, _bounds.Top + Header );

    /// <summary>The query's box in the search field, which the input method's window opens beside.</summary>
    private Rect2 QueryBounds => PaletteSearchField.Text( HeaderBounds, ChipWidth );

    /// <summary>Where typing shows: the palette's query box, or the top of Help, whose search has no field of its own.</summary>
    private Rect2 SearchTextBounds =>
        Id.Value == SurfaceNames.Palette ? QueryBounds : new( ContentBounds.Left, ContentBounds.Top, ContentBounds.Right, ContentBounds.Top + Header );

    /// <summary>The open step's chip is as wide as its title and padding, inside the field's plate.</summary>
    private float ChipWidth => _activeStep is null ? 0 : _chipWidth - 2 * PaletteLayoutNames.ChipInset;

    private bool ShowsClearButton => Id.Value == SurfaceNames.Palette && _query.Length > 0 && !InspectingShortcut;

    private Rect2 DrawnHeader => new( Drawn.Left, Drawn.Top, Drawn.Right, Drawn.Top + Header );

    /// <summary>The text cursor over the palette's search field and a pointing hand over its clear button; Help's search has no field.</summary>
    public string Cursor( Point2 point ) => PaletteSearchField.Cursor( DrawnHeader, point, Id.Value == SurfaceNames.Palette, ShowsClearButton );

    private void PaintPaletteHeader( DisplayListBuilder builder )
    {
        var text = _app.UiText.CommandPanel;
        var placeholder = InspectingShortcut ? text.PressKey : StepCommand is null ? text.SearchCommands : text.Choose;
        var search = new PaletteSearch( _query.Length == 0 ? placeholder : _query, _query.Length == 0, _activeStep?.Title, ChipWidth, ShowsClearButton );
        PaletteHeaderNodes.AddSearch( builder, HeaderBounds, search );

        var hint = WaitingShortcutHint;
        var footer = new Rect2( _bounds.Left, hint is null ? _bounds.Bottom - Footer : _bounds.Top + Header, _bounds.Right, _bounds.Bottom );
        PaletteHeaderNodes.AddFooter( builder, footer, text, FooterParts( ), hint );
    }

    private SceneThumbnailVisual? FocusedThumbnail
    {
        get
        {
            // Outside a step, only the empty palette's recent pages have one to show.
            if ( StepCommand is null && !string.IsNullOrWhiteSpace( _query ) )
            {
                return null;
            }

            var result = _preview.Shown ?? _results.GetValueOrDefault( _focus );

            return result?.Thumbnail;
        }
    }

    private void PaintThumbnail( DisplayListBuilder builder )
    {
        if ( FocusedThumbnail is not { } thumbnail )
        {
            return;
        }

        var inset = PaletteLayoutNames.ThumbnailInset;
        var bottom = MathF.Min( ContentBounds.Bottom - Footer - inset, ContentBounds.Top + Header + PaletteLayoutNames.ThumbnailHeight );
        var bounds = new Rect2( ContentBounds.Right - PaletteLayoutNames.ThumbnailWidth + inset, ContentBounds.Top + Header + inset,
            ContentBounds.Right - inset, bottom );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Thumbnail, 0 ), bounds, NodeSpace.Screen, thumbnail ) );
    }
}

/// <summary>What the palette's search field shows: the query or its placeholder, the open step's title in a chip, and whether it can be cleared.</summary>
internal readonly record struct PaletteSearch( string Text, bool Placeholder, string? StepTitle, float ChipWidth, bool Clearable );

/// <summary>The nodes of the palette's search field, laid out by <see cref="PaletteSearchField"/>, and of its footer.</summary>
internal static class PaletteHeaderNodes
{
    internal static void AddSearch( DisplayListBuilder builder, Rect2 header, PaletteSearch search )
    {
        // field
        var field = new WidgetVisual( WidgetKinds.SearchField, "" )
        {
            IconKey = search.StepTitle is null ? Names.ProtocolNames.MenuSearch : null,
            Clearable = search.Clearable
        };

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Field, 0 ), PaletteSearchField.Plate( header ), NodeSpace.Screen, field ) );

        // step chip
        if ( search.StepTitle is { } title )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.Chip, 0 ), PaletteSearchField.Chip( header, search.ChipWidth ), NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Button, title ) { Current = true, Look = Widgets.WidgetLook.Pill } ) );
        }

        // query
        var query = new WidgetVisual( WidgetKinds.TextField, search.Text, Focused: true )
        {
            Look = Widgets.WidgetLook.Search,
            Placeholder = search.Placeholder
        };

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Query, 0 ), PaletteSearchField.Text( header, search.ChipWidth ), NodeSpace.Screen, query ) );
    }

    /// <summary>The footer: its one line of text, the same as keycaps, and above them the hint a shortcut being waited for shows.</summary>
    internal static void AddFooter( DisplayListBuilder builder, Rect2 bounds, CommandPanelText text, PaletteFooterParts parts, string? hint )
    {
        var footer = new WidgetVisual( WidgetKinds.Hint, text.FooterLine( parts ) )
        {
            Look = Widgets.WidgetLook.Action,
            Detail = hint,
            Decoration = text.FooterKeys( parts )
        };

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Hint, 0 ), bounds, NodeSpace.Screen, footer ) );
    }
}

file static class LocalNames
{
    internal const string Field = "palette:field";

    internal const string Chip = "palette:chip";

    internal const string Query = "palette:query";

    internal const string Hint = "palette:hint";

    internal const string Thumbnail = "palette:thumbnail";

}
