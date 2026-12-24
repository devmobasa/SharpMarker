using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class TouchHelpPaintingTests
{
    private const int Width = 1280;

    private const int Height = 1000;

    private const string RenderDirectory = "artifacts/touch-help-renders";

    private const float GestureColumnFraction = 0.35f;

    private const float TextInsetPixels = 16;

    [Theory]
    [InlineData( false, false, false )]
    [InlineData( false, false, true )]
    [InlineData( false, true, false )]
    [InlineData( false, true, true )]
    [InlineData( true, false, false )]
    [InlineData( true, false, true )]
    [InlineData( true, true, false )]
    [InlineData( true, true, true )]
    public void BothLanguagesRenderTouchRowsWithoutClipping( bool chinese, bool quick, bool gestures )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        var uiText = chinese ? UiText.SimplifiedChinese : UiText.English;
        var config = new AppConfig { Touch = new( ) { Gestures = gestures, ThreeFingerTapRedo = true } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ), uiText: uiText );
        if ( !gestures )
        {
            app.Handle( new TouchFrame( 0, 1, 0, [new( 1, TouchSurfaceIdentity, new( 300, 400 ), TouchPhase.Down, 0, 0 )], Modifiers.None, false ) );
            app.Handle( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        }

        app.Execute( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        var nodes = app.Build( );
        var rows = nodes.Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.HelpGesture } ).ToArray( );
        var touchRows = rows.Where( node => IsTouchRow( ( WidgetVisual ) node.Payload, uiText ) );
        Assert.Equal( gestures ? 7 : 3, touchRows.Count( ) );
        foreach ( var row in rows )
        {
            var visual = Assert.IsType<WidgetVisual>( row.Payload );
            var width = row.Bounds.Width;
            if ( visual.Label.Length > 0 )
            {
                AssertFits( text, visual.Label, width * GestureColumnFraction, row.Bounds.Height, uiText.Language, fontSize: 13 );
                width *= 1 - GestureColumnFraction;
            }

            AssertFits( text, visual.Detail!, width, row.Bounds.Height, uiText.Language );
        }

        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, 1 );
        Assert.Contains( bitmap.Pixels, pixel => pixel.Alpha > 0 );
        var renders = Path.Combine( AppContext.BaseDirectory, RenderDirectory );
        Directory.CreateDirectory( renders );
        var language = chinese ? "zh-CN" : "en";
        var form = quick ? "quick-help" : "help";
        var setting = gestures ? "on" : "off";
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        using var output = File.Create( Path.Combine( renders, $"{form}-{language}-gestures-{setting}.png" ) );
        encoded.SaveTo( output );
    }

    private const long TouchSurfaceIdentity = 42;

    private static bool IsTouchRow( WidgetVisual row, UiText text )
    {
        var captions = text.CommandPanel.Touch.Values;

        return captions.Contains( row.Label ) || row.Detail is { } detail && captions.Contains( detail );
    }

    private static void AssertFits( SkiaTextLayoutEngine text, string value, float width, float height, string language, float fontSize = 11 )
    {
        var layout = text.Layout( value, new( SharpMarker.Domain.FontNames.Sans, fontSize ), MathF.Max( 1, width - TextInsetPixels ), language );
        Assert.True( layout.Size.Height <= height, $"{language}: {value} needs {layout.Size.Height}px in a {height}px row." );
    }
}
