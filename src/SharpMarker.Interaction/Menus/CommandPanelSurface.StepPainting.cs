using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private void PaintPaletteHeader( DisplayListBuilder builder )
    {
        if ( _step is not null )
        {
            var inset = PaletteLayoutNames.ChipInset;
            var chip = new Rect2( _bounds.Left + inset, _bounds.Top + inset, _bounds.Left + _chipWidth - inset, _bounds.Top + Header - inset );
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.Chip, 0 ), chip, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Button, _stepTitle ) { Current = true, Look = Widgets.WidgetLook.Pill } ) );
        }

        var placeholder = _step is null ? _app.UiText.CommandPanel.SearchCommands : _app.UiText.CommandPanel.Choose;
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Query, 0 ),
            new( _bounds.Left + _chipWidth, _bounds.Top, _bounds.Right, _bounds.Top + Header ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.TextField, _query.Length == 0 ? placeholder : _query, Focused: true ) ) );

        var footer = _paletteFooters.GetValueOrDefault( _focus, _app.UiText.CommandPanel.EnterToRunEscapeToClose );
        if ( _step is not null && _scope != PaletteKind.Commands )
        {
            footer = _stepFooter;
        }

        var hint = DisabledReason( ) ?? (Count == 0 ? _app.UiText.CommandPanel.NoMatches : footer);

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Hint, 0 ),
            new( _bounds.Left, _bounds.Bottom - Footer, _bounds.Right, _bounds.Bottom ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Hint, hint ) { Look = Widgets.WidgetLook.Action } ) );
    }

    private SceneThumbnailVisual? FocusedThumbnail
    {
        get
        {
            // Outside a step, only the empty palette's recent pages have one to show.
            if ( _step is null && !string.IsNullOrWhiteSpace( _query ) )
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

file static class LocalNames
{
    internal const string Chip = "palette:chip";

    internal const string Query = "palette:query";

    internal const string Hint = "palette:hint";

    internal const string Thumbnail = "palette:thumbnail";

}
