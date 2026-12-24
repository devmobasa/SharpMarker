using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class RedactionPanelTests
{
    [Fact]
    public void EveryFlyOutShapeHasADrawnIcon( )
    {
        string[] icons = ["tool.triangle", "tool.parallelogram", "tool.rhombus", "tool.freeform-polygon", "tool.stamp"];

        Assert.All( icons, icon => Assert.True( SharpMarker.Rendering.Painters.ToolbarIcons.Has( icon ), icon ) );
    }

    [Fact]
    public void EveryVisibleToolbarToolHasADrawnIconIncludingRedaction( )
    {
        var s = Scenario.Start( size: new( 2400, 1200 ) );
        s.App.ConfigureToolbar( s.App.State.Toolbar with { Layout = SharpMarker.Config.ToolbarLayout.Advanced } );
        string[] commands =
        [
            "enter_select_mode", "enter_pen_mode", "enter_highlighter_mode", "enter_callout_mode",
            "enter_object_eraser_mode", "toggle_laser_pointer", "enter_line_mode", "enter_arrow_mode", "enter_rectangle_mode",
            "enter_ellipse_mode", "enter_redaction_mode", "toggle_spotlight", "enter_text_mode"
        ];

        var nodes = s.App.Build( );
        var owners = commands
            .Select( name => s.App.Commands.Get( name ).Id.Value )
            .Append( "shapes" );

        foreach ( var owner in owners )
        {
            var node = Assert.Single( nodes.Where( item => item.Key.Owner == "toolbar:" + owner ) );
            var widget = Assert.IsType<WidgetVisual>( node.Payload );
            Assert.NotNull( widget.IconKey );
            Assert.True( SharpMarker.Rendering.Painters.ToolbarIcons.Has( widget.IconKey! ), widget.Label );
        }

        var redaction = Assert.Single( s
            .App.Build( )
            .Where( item => item.Key.Owner == "toolbar:tool.redaction" ) );

        Assert.Equal( "tool.redaction", Assert.IsType<WidgetVisual>( redaction.Payload )
            .IconKey );

        Assert.Equal( "Tools", s.App.Commands.Get( CommandNames.EnterRedactionMode )
            .Category );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 4800, 2400, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, s.App.Build( ), s.App.State.Viewport, 2 );
        Save( target, "redaction-icon", 2 );
    }

    [Fact]
    public void LiveRedactionDraftPaintsItsDocumentPrefixAndMatchesTheCommittedPixels( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = new InteractionController( new( ), new ManualTimeProvider( ), text, new( 400, 600 ) );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Execute( CommandNames.EnterRedactionMode );
        app.Handle( new PointerButton( 0, new( 100, 250 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 1, new( 240, 340 ), PointerButtons.Left, Modifiers.None ) );
        using var preview = new SKBitmap( 400, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var committed = new SKBitmap( 400, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var composer = new FrameComposer( text );
        composer.Render( preview, app.Build( ), app.State.Viewport );
        var previewColor = preview.GetPixel( 110, 260 );
        Assert.Equal( 255, previewColor.Alpha );
        Assert.Equal( 28, previewColor.Red );
        app.Handle( new PointerButton( 2, new( 240, 340 ), MouseButton.Left, false, Modifiers.None ) );
        composer.Render( committed, app.Build( ), app.State.Viewport );
        for ( var y = 240; y < 350; y++ )
        {
            for ( var x = 90; x < 250; x++ )
            {
                Assert.Equal( preview.GetPixel( x, y ), committed.GetPixel( x, y ) );
            }
        }
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void RedactionControlsAndPropertiesRemainReachableOnAFourHundredPixelOutput( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = new InteractionController( new( ), new ManualTimeProvider( ), text, new( 400, 600 ) );
        app.Execute( CommandNames.EnterRedactionMode );
        Assert.Equal( Tool.Redaction, app.State.Session.Tools.CurrentTool );
        var nodes = app.Build( );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual { Label: "Secure" } );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label.StartsWith( "More styl", StringComparison.Ordinal ) );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var composer = new FrameComposer( text );
        composer.Render( target, nodes, app.State.Viewport, scale );
        Save( target, "redaction-tool", scale );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Handle( new PointerButton( 5, new( 100, 250 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 6, new( 240, 340 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 7, new( 240, 340 ), MouseButton.Left, false, Modifiers.None ) );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        app.Execute( CommandNames.OpenSelectionProperties );
        nodes = app.Build( );
        Assert.Contains( nodes, node => node.Key.Owner == "properties:redactionMode:Secure" && node.Payload is WidgetVisual { Checked: true } );
        Assert.DoesNotContain( nodes, node => node.Payload is WidgetVisual { Label: "Opacity" } );
        var blur = Assert.Single( nodes.Where( node => node.Key.Owner == "properties:redactionMode:Blur · visual only" ) );
        app.Handle( new PointerButton( 8, blur.Bounds.Center, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 9, blur.Bounds.Center, MouseButton.Left, false, Modifiers.None ) );
        nodes = app.Build( );

        // The mode is a segmented choice; Blur and Pixelate add their visual-only warning as an inline hint.
        Assert.Contains( nodes,
            node => node.Key.Owner == "properties:redactionMode:Blur · visual only" && node.Payload is WidgetVisual { Label: "Blur", Checked: true } );

        Assert.Contains( nodes,
            node => node.Payload is WidgetVisual { Kind: WidgetKind.CaptionHint } visual && visual.Label.Contains( "visual only", StringComparison.Ordinal ) );

        foreach ( var node in nodes.Where( node => node.Key.Owner.StartsWith( "properties:", StringComparison.Ordinal ) ) )
        {
            Assert.InRange( node.Bounds.Left, 0, 400 );
            Assert.InRange( node.Bounds.Right, 0, 400 );
        }

        composer.Render( target, nodes, app.State.Viewport, scale );
        Save( target, "redaction-properties", scale );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void FourHundredPixelMoreStylesShowsLabelsAndCompactColorsWithoutClipping( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = new InteractionController( new( ), new ManualTimeProvider( ), text, new( 400, 600 ) );
        app.Execute( CommandNames.EnterArrowMode );
        var more = Assert.Single( app
            .Build( )
            .Where( node => node.Key.Owner == "toolbar:style-more" ) );

        Assert.Equal( "More styles…", Assert.IsType<WidgetVisual>( more.Payload )
            .Label );

        Assert.True( more.Bounds.Width >=
                     text.Layout( "More styles…", new( "Sans", 12 ), null )
                         .Size.Width +
                     16 );

        app.Handle( new PointerButton( 0, more.Bounds.Center, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 1, more.Bounds.Center, MouseButton.Left, false, Modifiers.None ) );
        var nodes = app.Build( );
        var picker = Assert.Single( nodes.Where( node => node.Key.Owner == "toolbar-popup:picker" ) );
        Assert.Equal( 36, picker.Bounds.Width );
        foreach ( var node in nodes.Where( node => node.Key.Owner.StartsWith( "toolbar-popup:", StringComparison.Ordinal ) && node.Payload is WidgetVisual ) )
        {
            var visual = Assert.IsType<WidgetVisual>( node.Payload );
            Assert.InRange( node.Bounds.Right, 0, 400 );
            if ( visual.Kind == WidgetKind.Swatch )
            {
                Assert.InRange( node.Bounds.Width, 20, 32 );
            }
            else if ( visual.Kind is WidgetKind.Button or WidgetKind.Toggle )
            {
                Assert.Null( visual.IconKey );
                Assert.NotEmpty( visual.Label );
            }
        }

        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var composer = new FrameComposer( text );
        composer.Render( target, nodes, app.State.Viewport, scale );
        Save( target, "more-styles", scale );
    }

    private static void Save( SKBitmap pixels, string name, float scale )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var png = pixels.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, name + (scale == 2 ? "-scale2.png" : "-fractional.png") ), png.ToArray( ) );
    }
}
