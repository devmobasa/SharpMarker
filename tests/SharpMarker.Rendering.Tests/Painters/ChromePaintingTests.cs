using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ChromePaintingTests
{
    [Fact]
    public void PolygonToolbarControlHasADistinctVectorIcon( ) => Assert.True( SharpMarker.Rendering.Painters.ToolbarIcons.Has( "tool.polygon" ) );

    [Fact]
    public void HighlightPointerToolbarControlHasAVectorIcon( ) =>
        Assert.True( SharpMarker.Rendering.Painters.ToolbarIcons.Has( "tool.highlight-pointer" ) );

    [Fact]
    public void DeliveryCancelHasAVisibleButtonAtRest( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var panel = new DisplayNode( new( NodeLayer.Chrome, "delivery", 0 ), new( 20, 20, 200, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Panel, "" ) );
        var cancel = new DisplayNode( new( NodeLayer.Chrome, "delivery-cancel", 0 ), new( 130, 20, 200, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.ActionButton, "Cancel" ) );

        composer.Render( target, ComposerTests
            .Frame( [], panel )
            .Add( cancel ), new( new( 400, 300 ) ) );

        Assert.NotEqual( target.GetPixel( 40, 52 ), target.GetPixel( 140, 52 ) );
    }

    /// <summary>
    /// The zoom pill's Reset at 100% cannot act: like the greyed − beside it, it keeps only its muted label, so the pill reads as one strip
    /// rather than holding an empty field.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ADisabledActionButtonDrawsNoPlate( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        using var target = ComposerTests.Target( );
        var panel = new DisplayNode( new( NodeLayer.Chrome, "zoom-pill", 0 ), new( 20, 20, 200, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Panel, "" ) );
        var reset = new DisplayNode( new( NodeLayer.Chrome, "zoom-pill:reset", 0 ), new( 130, 20, 200, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.ActionButton, "Reset", Enabled: false ) );

        composer.Render( target, ComposerTests
            .Frame( [], panel )
            .Add( reset ), new( new( 400, 300 ) ) );

        Assert.Equal( target.GetPixel( 40, 52 ), target.GetPixel( 140, 52 ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ButtonStatePreservesRoundedIslandCorners( bool active )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var panel = new DisplayNode( new( NodeLayer.Chrome, "panel", 0 ), new( 20, 20, 100, 62 ), NodeSpace.Screen, new WidgetVisual( WidgetKind.Panel, "" ) );
        var button = new DisplayNode( new( NodeLayer.Chrome, "button", 0 ), panel.Bounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, "Tool" ) { Checked = active } );

        composer.Render( target, ComposerTests
            .Frame( [], panel )
            .Add( button ), new( new( 400, 300 ) ) );

        Assert.Equal( new SKColor( 250, 250, 250 ), target.GetPixel( 20, 20 ) );
        Assert.NotEqual( new SKColor( 250, 250, 250 ), target.GetPixel( 25, 35 ) );
    }

    [Fact]
    public void ShortcutBadgeCannotPaintOutsideItsRow( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var row = new DisplayNode( new( NodeLayer.Chrome, "command", 0 ), new( 20, 20, 170, 55 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Command, "A long command name that must stay inside its row" ) { Shortcut = "Ctrl+Shift+Alt+R" } );

        composer.Render( target, ComposerTests.Frame( [], row ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 250, 250, 250 ), target.GetPixel( 175, 37 ) );
    }

    [Fact]
    public void NoticeTextTakesPriorityOverLongStatusText( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = ComposerTests.Target( );
        using var noticeOnly = ComposerTests.Target( );
        var bounds = new Rect2( 0, 260, 400, 292 );
        var notice = "Session is locked";
        var node = new DisplayNode( new( NodeLayer.Chrome, TestNodeNames.Status, 0 ), bounds, NodeSpace.Screen,
            new StatusVisual( "Scene 32 of 32 with a very long title · Pen · 6 px · Help", notice ) );

        composer.Render( actual, ComposerTests.Frame( [], node ), new( new( 400, 300 ) ) );
        using var referenceComposer = new FrameComposer( text );
        referenceComposer.Render( noticeOnly, ComposerTests.Frame( [], node with { Payload = new StatusVisual( "", notice ) } ), new( new( 400, 300 ) ) );
        var ink = 0;
        for ( var y = 260; y < 292; y++ )
        {
            for ( var x = 0; x < 110; x++ )
            {
                Assert.Equal( noticeOnly.GetPixel( x, y ), actual.GetPixel( x, y ) );
                if ( actual.GetPixel( x, y )
                         .Red >
                     150 )
                {
                    ink++;
                }
            }
        }

        Assert.True( ink > 30 );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LongHelpAndStatusLabelsPaintAnEllipsisInsteadOfClippedLetters( bool status )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var actualComposer = new FrameComposer( text );
        using var referenceComposer = new FrameComposer( text );
        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var width = text.Layout( "Hello…", new( "Sans", 13 ), null )
                        .Size.Width +
                    16;

        var bounds = new Rect2( 20, 20, 20 + width, 55 );
        var node = new DisplayNode( new( NodeLayer.Chrome, "long-label", 0 ), bounds, NodeSpace.Screen,
            status ? new StatusVisual( "HelloWWWWWWWWWWWWWW", null ) : new WidgetVisual( WidgetKind.Command, "HelloWWWWWWWWWWWWWW" ) );

        var reference = node with { Payload = status ? new StatusVisual( "Hello…", null ) : new WidgetVisual( WidgetKind.Command, "Hello…" ) };
        actualComposer.Render( actual, ComposerTests.Frame( [], node ), new( new( 400, 300 ) ) );
        referenceComposer.Render( expected, ComposerTests.Frame( [], reference ), new( new( 400, 300 ) ) );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Theory]
    [InlineData( WidgetKind.Button )]
    [InlineData( WidgetKind.Swatch )]
    public void ColorControlsPaintVisibleFocusAboveTheirFill( WidgetKind kind )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var widget = new DisplayNode( new( NodeLayer.Chrome, "color", 0 ), new( 20, 20, 60, 60 ), NodeSpace.Screen,
            new WidgetVisual( kind, "", Focused: true ) { Color = new Rgba( 255, 0, 0 ) } );

        composer.Render( pixels, ComposerTests.Frame( [], widget ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 32, 114, 213 ), pixels.GetPixel( 40, 21 ) );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void NarrowArrowOverflowKeepsItsControlsInsideTheOutput( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.EnterArrowMode );

        var more = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == "toolbar:style-more" ) );

        s
            .Press( more.Bounds.Center.X, more.Bounds.Center.Y )
            .Release( );

        var nodes = s.App.Build( );
        var heads = nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:arrow-heads-", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.Equal( 3, heads.Length );
        Assert.All( heads, head =>
        {
            Assert.InRange( head.Bounds.Left, 0, 400 );
            Assert.InRange( head.Bounds.Right, 0, 400 );
            Assert.True( head.Bounds.Width >= 40 );
        } );

        Assert.Contains( nodes, node => node.Key.Owner == "toolbar-popup:arrow-style-curved" );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, nodes, s.App.State.Viewport, scale );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, scale == 2 ? "arrow-400-scale2.png" : "arrow-400-fractional.png" ), encoded.ToArray( ) );
        }
    }
}
