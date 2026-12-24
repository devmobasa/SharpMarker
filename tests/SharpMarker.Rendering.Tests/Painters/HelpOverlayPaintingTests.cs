using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Rendering.Tests;

public sealed class HelpOverlayPaintingTests
{
    private const int Width = 800;

    private const int Height = 600;

    private const long TouchSurfaceIdentity = 42;

    private const float TouchGestureColumnFraction = 0.35f;

    [Theory]
    [InlineData( false, 1 )]
    [InlineData( false, 2 )]
    [InlineData( true, 1 )]
    [InlineData( true, 2 )]
    public void TouchActionsAndTheDisabledHintUseTheAuthoredHelpTextColor( bool gestures, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );

        var config = new AppConfig
        {
            Touch = new( ) { Gestures = gestures, ThreeFingerTapRedo = true },
            Overlay = new( )
            {
                HelpFontSize = 19,
                HelpLineHeight = 38,
                HelpPadding = 12,
                HelpBackground = "#204060",
                HelpTextColor = "#ffff00"
            }
        };

        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ) );
        if ( !gestures )
        {
            app.Handle( new TouchFrame( 0, 1, 0, [new( 1, TouchSurfaceIdentity, new( 300, 400 ), TouchPhase.Down, 0, 0 )], Modifiers.None, false ) );
            app.Handle( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        }

        app.Execute( CommandNames.ToggleHelp );
        var nodes = app.Build( );
        var rows = nodes.Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.HelpGesture } ).ToArray( );
        Assert.Equal( gestures ? 7 : 3, rows.Length );

        using var bitmap = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, scale );
        foreach ( var row in rows )
        {
            AssertTouchDescriptionInk( bitmap, row, scale );
        }
    }

    private static void AssertTouchDescriptionInk( SKBitmap bitmap, DisplayNode row, int scale )
    {
        var visual = Assert.IsType<WidgetVisual>( row.Payload );
        var left = row.Bounds.Left;
        if ( visual.Label.Length > 0 )
        {
            left += row.Bounds.Width * TouchGestureColumnFraction;
        }

        var area = new SKRectI( ( int ) MathF.Ceiling( left * scale ), ( int ) MathF.Ceiling( row.Bounds.Top * scale ),
            ( int ) MathF.Floor( row.Bounds.Right * scale ), ( int ) MathF.Floor( row.Bounds.Bottom * scale ) );

        using var description = new SKBitmap( );
        Assert.True( bitmap.ExtractSubset( description, area ) );
        Assert.Contains( description.Pixels, pixel => pixel == SKColors.Yellow );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [Trait( "Category", "Linux" )]
    public void StyledHelpHasStablePixelsAndUsesAuthoredColors( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var config = new AppConfig
        {
            Overlay = new( )
            {
                HelpFontSize = 19,
                HelpLineHeight = 38,
                HelpPadding = 12,
                HelpBackground = "#204060",
                HelpBorderColor = "#ff00ff",
                HelpBorderWidth = 3,
                HelpTextColor = "#ffff00"
            }
        };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ) );
        app.Execute( CommandNames.ToggleHelp );
        var nodes = app.Build( );
        var panel = nodes.Single( node => node.Key.Owner == "help:panel" );
        using var bitmap = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, scale );
        Assert.Equal( new SKColor( 32, 64, 96 ), bitmap.GetPixel( ( int ) (panel.Bounds.Left + 6) * scale, ( int ) panel.Bounds.Center.Y * scale ) );
        Assert.Contains( bitmap.Pixels, pixel => pixel.Red > 240 && pixel.Green > 240 && pixel.Blue < 10 );
        Assert.Contains( bitmap.Pixels, pixel => pixel.Red > 240 && pixel.Green < 10 && pixel.Blue > 240 );
        var shortcut = nodes.Single( node => node.Key.Owner == TestNodeNames.HelpRow && node.Payload is WidgetVisual { Shortcut: "Stylus Primary" } );
        AssertShortcutRoom( bitmap, text, shortcut.Bounds, scale );
        GoldenTests.Compare( "help-styled-" + scale + ".png", bitmap );
    }

    private static void AssertShortcutRoom( SKBitmap bitmap, SkiaTextLayoutEngine text, Rect2 row, int scale )
    {
        var first = int.MaxValue;
        var last = int.MinValue;
        var y = ( int ) row.Center.Y * scale;
        for ( var x = ( int ) (row.Left + row.Width / 2) * scale; x < row.Right * scale; x++ )
        {
            if ( bitmap.GetPixel( x, y ) == ChromePalette.Dark.Badge )
            {
                first = Math.Min( first, x );
                last = Math.Max( last, x );
            }
        }

        var required = text.Layout( "Stylus Primary", new( FontNames.Sans, 11f * 19 / 13 ), null ).Size.Width;
        Assert.True( last >= first && last - first + 1 >= (required + 8) * scale, "The Help shortcut badge cuts off its scaled label." );
    }

    [Fact]
    public void ReloadingUnsetColorsRestoresThemePixelsAndDoesNotStyleTheNextPalette( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ) );
        app.Execute( CommandNames.ToggleHelp );
        using var baseline = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var actual = new SKBitmap( baseline.Info );
        composer.Render( baseline, app.Build( ), app.State.Viewport, 1 );
        app.ApplyConfiguration( config with
        {
            Overlay = config.Overlay with { HelpFontSize = 24, HelpBackground = "#123456", HelpTextColor = "#ffff00", HelpBorderWidth = 0 }
        } );
        composer.Render( actual, app.Build( ), app.State.Viewport, 1 );
        Assert.NotEqual( baseline.Bytes, actual.Bytes );
        app.ApplyConfiguration( config );
        composer.Render( actual, app.Build( ), app.State.Viewport, 1 );
        Assert.Equal( baseline.Bytes, actual.Bytes );
        app.ApplyConfiguration( config with { Overlay = config.Overlay with { HelpFontSize = 24, HelpTextColor = "#ffff00" } } );
        composer.Render( actual, app.Build( ), app.State.Viewport, 1 );
        app.Execute( CommandNames.ToggleHelp );
        app.Execute( CommandNames.OpenCommandPalette );
        var nodes = app.Build( );
        composer.Render( actual, nodes, app.State.Viewport, 1 );
        using var fresh = new FrameComposer( text );
        fresh.Render( baseline, nodes, app.State.Viewport, 1 );
        Assert.Equal( baseline.Bytes, actual.Bytes );
    }
}
