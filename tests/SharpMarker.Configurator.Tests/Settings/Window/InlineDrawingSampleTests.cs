using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

public sealed class InlineDrawingSampleTests
{
    [AvaloniaFact]
    public async Task CanvasProfileEditsRepaintBothDrawingPreviews( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var image = await Sample( window, "defaultThickness" );
            var before = image.RenderCount;
            var large = AboutWindowTests.Find<StylePreviewImage>( window, StylePreviewNames.Image( StylePreviewBoard.Whiteboard ) );
            large.BringIntoView( );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            var largeBefore = large.RenderCount;
            Assert.True( largeBefore > 0 );
            EditorTests.SelectSection( window, RenderProfileNames.Section );

            AboutWindowTests.SelectRadio( window, "profile_pick_print" );
            var shown = await Sample( window, "defaultThickness" );

            Assert.Same( image, shown );
            Assert.True( image.RenderCount > before );

            large.BringIntoView( );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );

            Assert.True( large.RenderCount > largeBefore );
            await ScreenshotScales.CaptureAll( window, "drawing-preview-starting-profile" );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task ThicknessEditsRepaintSmoothingOnceItScrollsIntoView( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            window.SetRenderScaling( 2 );
            var text = await Sample( window, "fontSize" );
            var ink = await Sample( window, "defaultThickness" );
            var slider = AboutWindowTests.Find<Slider>( window, "drawing_defaultThickness_adjust" );
            var smoothing = await Sample( window, "smoothingPasses" );
            var scroll = smoothing.FindAncestorOfType<ScrollViewer>( )!;

            PageScroll.ScrollTo( scroll, default );
            await AboutWindowTests.Settle( );

            var viewport = smoothing.FindAncestorOfType<ScrollContentPresenter>( )!;
            var smoothingTop = smoothing.TranslatePoint( default, viewport )!.Value.Y;
            Assert.True( smoothing.IsEffectivelyVisible );
            Assert.True( smoothingTop >= viewport.Bounds.Height );
            Assert.False( smoothing.IsInViewport );
            var inkRenders = ink.RenderCount;
            var textRenders = text.RenderCount;
            var smoothingRenders = smoothing.RenderCount;

            slider.Value = 16;
            await AboutWindowTests.Settle( );
            slider.Value = 20;
            await AboutWindowTests.Settle( );

            Assert.Equal( 20, document.Config.Drawing.DefaultThickness );
            Assert.Equal( inkRenders, ink.RenderCount );
            Assert.Equal( textRenders, text.RenderCount );
            Assert.Equal( smoothingRenders, smoothing.RenderCount );

            await Sample( window, "smoothingPasses" );

            Assert.Equal( smoothingRenders + 1, smoothing.RenderCount );

            await Sample( window, "fontSize" );

            Assert.Equal( textRenders, text.RenderCount );

            await Sample( window, "defaultThickness" );
            Assert.Equal( inkRenders + 1, ink.RenderCount );
            await ScreenshotScales.CaptureAll( window, "drawing-ink-after-thickness-edit" );
            await Sample( window, "smoothingPasses" );
            await ScreenshotScales.CaptureAll( window, "drawing-smoothing-after-thickness-edit" );
        } );
    }

    [AvaloniaFact]
    public async Task PenThicknessAndHaloUpdateTheirInlineSampleWithoutSaving( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var image = await Sample( window, "defaultThickness" );
            var slider = AboutWindowTests.Find<Slider>( window, "drawing_defaultThickness_adjust" );
            var initial = image.RenderCount;

            slider.Value = 16;
            await AboutWindowTests.Settle( );

            Assert.Equal( 16, document.Config.Drawing.DefaultThickness );
            Assert.True( image.RenderCount > initial );
            Assert.Equal( DrawingDefaultLimits.DefaultThickness, document.SavedConfig.Drawing.DefaultThickness );

            var afterThickness = image.RenderCount;
            var halo = AboutWindowTests.Find<ComboBox>( window, "drawing_strokeHalo" );
            halo.SelectedItem = "on";
            await AboutWindowTests.Settle( );

            Assert.Equal( StrokeHalo.On, document.Config.Drawing.StrokeHalo );
            Assert.True( image.RenderCount > afterThickness );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task FontSizeUpdatesTheSampleInsideTheTextGroup( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var image = await Sample( window, "fontSize" );
            var size = AboutWindowTests.Find<NumericUpDown>( window, "drawing_fontSize" );
            var initial = image.RenderCount;

            size.Value = 30;
            await AboutWindowTests.Settle( );

            Assert.Equal( 30, document.Config.Drawing.FontSize );
            Assert.True( image.RenderCount > initial );
        }, section: SettingsCatalogNames.Drawing );
    }

    private static async Task<StylePreviewImage> Sample( EditorWindow window, string key )
    {
        EditorTests.OpenSetting( window, SettingsCatalogNames.Drawing, key );
        window.UpdateLayout( );
        var image = AboutWindowTests.Find<StylePreviewImage>( window, FieldNames.Of( SettingsCatalogNames.Drawing, key ) + "_sample" );
        image.BringIntoView( new Rect( image.Bounds.Size ) );
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );

        Assert.NotNull( image.Source );
        Assert.Contains( image.GetVisualAncestors( ), ancestor => ancestor.Name?.StartsWith( "settings_card_drawing", StringComparison.Ordinal ) == true );

        return image;
    }
}
