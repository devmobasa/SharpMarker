using Avalonia.Automation;
using Avalonia.Controls;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class PresetsPage : ISettingsPage
{
    private readonly List<StylePreviewImage> _slotPreviews = [];

    private readonly List<StylePreviewImage> _presetPreviews = [];

    private readonly Func<StylePreviewRenderer> _previewRenderer;

    internal Control SlotPreview( int index )
    {
        var name = PresetsNames.Scope( PresetsNames.SlotPrefix, index ) + StylePreviewNames.StripSuffix;
        if ( Slot( index ) is null )
        {
            return EmptyStylePreview.Create( name, Text.Previews.Empty );
        }

        var image = new StylePreviewImage( name,
            ( width, height, scale ) => _previewRenderer( ).RenderPreset( Slot( index )!, width, height, scale, Text.Previews, _config( ) ),
            reason => PreviewFailure( name, reason ) )
        { Width = StylePreviewNames.SlotWidth, Height = StylePreviewNames.SlotHeight, Tag = index };
        AutomationProperties.SetName( image, Text.Presets.Slot( index, Slot( index ) ) );
        _slotPreviews.Add( image );

        return image;
    }

    internal Control PresetPreview( int index )
    {
        var name = PresetsNames.Scope( PresetsNames.PresetPrefix, index ) + StylePreviewNames.StripSuffix;
        var image = new StylePreviewImage( name,
            ( width, height, scale ) => _previewRenderer( ).RenderPreset( Library.Presets[index], width, height, scale, Text.Previews, _config( ) ),
            reason => PreviewFailure( name, reason ) )
        { Width = StylePreviewNames.PresetWidth, Height = StylePreviewNames.PresetHeight, Tag = index };
        AutomationProperties.SetName( image, Library.Presets[index].Name );
        _presetPreviews.Add( image );

        return image;
    }

    private void RefreshPreviews( )
    {
        var drawing = _config( ).Drawing;
        foreach ( var image in _slotPreviews )
        {
            image.Show( (Slot( ( int ) image.Tag! ), drawing.StrokeHalo, drawing.TextHaloColor) );
        }

        foreach ( var image in _presetPreviews )
        {
            var preset = Library.Presets.ElementAtOrDefault( ( int ) image.Tag! );
            if ( preset is null )
            {
                image.Show( null );

                continue;
            }

            image.Show( (new PresetSlot( preset.Tool, preset.Style, preset.Text ), drawing.StrokeHalo, drawing.TextHaloColor) );
            AutomationProperties.SetName( image, preset.Name );
        }
    }

    private void PreviewFailure( string name, string? reason )
    {
        var image = _slotPreviews
            .Concat( _presetPreviews )
            .FirstOrDefault( preview => preview.Name == name );
        if ( image is not null )
        {
            AutomationProperties.SetHelpText( image, reason is null ? null : Text.Previews.Failure( reason ) );
        }
    }

    private static void DisposePreviews( List<StylePreviewImage> images )
    {
        foreach ( var image in images )
        {
            image.Dispose( );
        }

        images.Clear( );
    }

    public void Dispose( )
    {
        DisposePreviews( _slotPreviews );
        DisposePreviews( _presetPreviews );
    }
}
