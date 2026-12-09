using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private StylePreviewRenderer? _previewRenderer;

    private StylePreviewCard? _drawingPreview;

    private StylePreviewBackground _previewBackground;

    private readonly List<ChromePreviewRow> _chromePreviews = [];

    private bool _desktopMotionReduced;

    private bool IsPreviewMotionReduced( )
    {
        if ( _session.Document.Config.Ui.ReducedMotion == ReducedMotion.Auto )
        {
            return _desktopMotionReduced;
        }

        return _session.Document.Config.Ui.MotionReduced;
    }

    private FieldParts WithChromePreview( FieldContext context, FieldParts parts )
    {
        var kind = (context.Section, context.Key) switch
        {
            (ConfiguratorSections.ClickHighlight, LocalNames.Radius ) => ChromePreviewKind.ClickHighlight,
            (ConfiguratorSections.InputHud, SettingNames.FontSize ) => ChromePreviewKind.InputHud,
            (TokenNames.Overlay, StatusBarNames.FontSizeKey ) => ChromePreviewKind.StatusBar,
            (TokenNames.Overlay, ZoomPillNames.FontSizeKey ) => ChromePreviewKind.ZoomPill,
            (TokenNames.Overlay, SpotlightSettingNames.DimOpacity ) => ChromePreviewKind.Spotlight,
            _ => ( ChromePreviewKind? ) null
        };

        if ( kind is null )
        {
            return DrawingSampleField.Attach( context, parts, Draft, _text, ( ) => PreviewRenderer, _appearancePreviews );
        }

        var preview = new ChromePreviewRow( context.Name + LocalNames.PreviewSuffix, kind.Value, ( ) => _session.Document.Config,
            ( ) => PreviewRenderer, _text.Structure, _text.Previews, IsPreviewMotionReduced, _text.ChromePreviews );
        _chromePreviews.Add( preview );

        return parts with { Below = preview };
    }

    private StylePreviewRenderer PreviewRenderer => _previewRenderer ??= new( );

    /// <summary>The Drawing page's preview, between its tabs and its cards, on the tabs whose settings it draws; none for other pages.</summary>
    private (Control View, string[] Tabs)? DrawingPreview( string section )
    {
        if ( section != StylePreviewNames.Drawing )
        {
            return null;
        }

        _drawingPreview = new StylePreviewCard( _text, ( ) => _session.Document.Config, ( ) => PreviewRenderer, _previewBackground,
            background => _previewBackground = background );

        // The preview draws ink, text and arrows, so it shows on those tabs and leaves the others their room.
        return (_drawingPreview.View, [SettingsTabNames.Ink, SettingsTabNames.Shapes]);
    }

    private void RetirePreviewViews( )
    {
        foreach ( var preview in _appearancePreviews )
        {
            preview.Dispose( );
        }

        _appearancePreviews.Clear( );
        _drawingPreview?.Dispose( );
        foreach ( var page in _pages.Values )
        {
            page.Dispose( );
        }

        foreach ( var preview in _chromePreviews )
        {
            preview.Dispose( );
        }

        _chromePreviews.Clear( );
    }

    private void ClosePreviews( )
    {
        RetirePreviewViews( );
        _previewRenderer?.Dispose( );
    }

    private bool RevealPreview( string section, string key )
    {
        if ( section != StylePreviewNames.Drawing || key != StylePreviewNames.Key || _drawingPreview is null )
        {
            return false;
        }

        var card = _drawingPreview.View;
        if ( !card.IsVisible )
        {
            Generated( section )?.ShowTabOf( StructureNames.Ink );
        }

        PageScroll.BringIntoView( card );
        card.Focus( );
        RowSpotlight.Show( card );

        return true;
    }
}

file static class LocalNames
{
    internal const string Radius = "radius";

    internal const string PreviewSuffix = "_preview";
}
