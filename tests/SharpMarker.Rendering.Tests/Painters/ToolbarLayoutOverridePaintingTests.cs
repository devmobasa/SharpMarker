using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using SkiaSharp;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Rendering.Tests;

/// <summary>The Settings grid and the Customize grid paint fully inside their popup, with the current layout's column tinted.</summary>
public sealed class ToolbarLayoutOverridePaintingTests
{
    private const int OutputWidth = 900;

    private const int OutputHeight = 1000;

    private const string ScreenshotFolder = "WAYSCRIBER_SCREENSHOT_OUTPUT";

    private const string PopupBack = "toolbar-popup:back";

    [Fact]
    public void TheSettingsGridPaintsInsideItsPopupWithTheCurrentColumnTinted( )
    {
        var toolbar = new ToolbarConfig( )
            .WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false )
            .WithValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.ShortcutHints, true );

        var s = Open( toolbar, TokenNames.Settings );
        var nodes = s.App.Build( );

        AssertInside( nodes, "toolbar-popup:setting" );
        AssertInside( nodes, "toolbar-popup:head:" );

        using var bitmap = Render( s );
        Save( bitmap, "layout-grid-settings.png" );
        AssertTinted( bitmap, nodes, "toolbar-popup:setting:icons:Simple", "toolbar-popup:setting:icons:Regular" );
    }

    [Fact]
    public void CustomizePaintsTheItemGridInsideItsPopupWithTheCurrentColumnTinted( )
    {
        var toolbar = new ToolbarConfig( ).WithItemShownIn( ToolbarLayout.Advanced, CommandIds.ToolPen, false );
        var s = Open( toolbar, "customize" );
        var nodes = s.App.Build( );

        AssertInside( nodes, "toolbar-popup:cell:" );
        AssertInside( nodes, "toolbar-popup:dash:" );
        AssertInside( nodes, "toolbar-popup:earlier:" );

        using var bitmap = Render( s );
        Save( bitmap, "layout-grid-customize.png" );
        AssertTinted( bitmap, nodes, "toolbar-popup:cell:tool.pen:Simple", "toolbar-popup:cell:tool.pen:Regular" );
    }

    private static void AssertInside( IReadOnlyList<DisplayNode> nodes, string prefix )
    {
        var popup = nodes.Single( node => node.Key.Owner == PopupBack ).Bounds;

        var matching = nodes
            .Where( node => node.Key.Owner.StartsWith( prefix, StringComparison.Ordinal ) )
            .ToArray( );

        Assert.NotEmpty( matching );
        foreach ( var node in matching )
        {
            Assert.True( node.Bounds.Left >= popup.Left && node.Bounds.Right <= popup.Right, node.Key.Owner );
        }
    }

    /// <summary>The corner of a current-column cell is not the corner of the same cell in another column.</summary>
    private static void AssertTinted( SKBitmap bitmap, IReadOnlyList<DisplayNode> nodes, string current, string other )
    {
        var tinted = nodes.Single( node => node.Key.Owner == current ).Bounds;

        var plain = nodes.Single( node => node.Key.Owner == other ).Bounds;

        Assert.NotEqual( bitmap.GetPixel( ( int ) tinted.Left + 2, ( int ) tinted.Top + 1 ), bitmap.GetPixel( ( int ) plain.Left + 2, ( int ) plain.Top + 1 ) );
    }

    private static Scenario Open( ToolbarConfig toolbar, string pane )
    {
        var s = Scenario.Start( Scenario.StillToolbar( new AppConfig { Toolbar = toolbar with { Layout = ToolbarLayout.Simple } } ),
            size: new( OutputWidth, OutputHeight ) );

        s.App.OpenToolbarMenu( pane, new( 300, 50, 340, 84 ) );

        return s;
    }

    private static SKBitmap Render( Scenario s )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var bitmap = new SKBitmap( OutputWidth, OutputHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( bitmap, s.App.Build( ), s.App.State.Viewport, 1 );

        return bitmap;
    }

    private static void Save( SKBitmap bitmap, string name )
    {
        if ( Environment.GetEnvironmentVariable( ScreenshotFolder ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var png = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, name ), png.ToArray( ) );
    }
}
