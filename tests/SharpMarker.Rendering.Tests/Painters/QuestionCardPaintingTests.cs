using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class QuestionCardPaintingTests
{
    private const int Width = 190;

    private const int Height = 240;

    private const int FirstDisclosureLine = 2;

    private const float DetailInset = 8;

    private static readonly TextStyle DetailFont = new( FontNames.Sans, 12 );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ANarrowQuestionCardPaintsTheWholeWarningAndBothButtons( bool chinese )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = QuestionController( text, ui, Height );

        Assert.NotNull( app.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );

        var frame = app.Build( );
        var warning = frame.Where( IsDisclosure ).ToArray( );
        using var rendered = Render( text, app, frame );
        using var background = Render( text, app, [.. frame.Where( static node => !IsDisclosure( node ) && !IsButton( node ) )] );
        Save( rendered, chinese ? "question-card-zh-CN.png" : "question-card-en.png" );

        Assert.True( warning.Length > 1 );
        var lines = warning.Select( node => Assert.IsType<WidgetVisual>( node.Payload ).Label );
        Assert.Equal( ui.Capture.QuestionOriginalPixels.Replace( " ", "" ), string.Concat( lines ).Replace( " ", "" ) );
        foreach ( var line in warning )
        {
            var label = Assert.IsType<WidgetVisual>( line.Payload ).Label;
            var measured = text.Layout( label, DetailFont, null, ui.Language ).Size.Width;

            Assert.True( measured <= line.Bounds.Width - 2 * DetailInset );
            Assert.True( HasInk( rendered, background, line.Bounds ), label );
        }

        AssertButtonPainted( frame, rendered, background, ui.Capture.QuestionSend );
        AssertButtonPainted( frame, rendered, background, ui.Capture.Cancel );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AShortOutputCannotOpenAQuestionWithAWrappedWarning( bool chinese )
    {
        const int ShortHeight = 132;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = QuestionController( text, ui, ShortHeight );

        var question = app.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );

        Assert.Null( question );
        Assert.Equal( ui.Capture.QuestionNeedsSpace, app.State.Notices.Text );
    }

    private static InteractionController QuestionController( SkiaTextLayoutEngine text, UiText ui, int height )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false } };

        return new( config, new ManualTimeProvider( ), text, new( Width, height ), uiText: ui ) { DirectCapture = true };
    }

    private static bool IsDisclosure( DisplayNode node ) => node.Key.Owner == "recoveries:label" && node.Key.Local >= FirstDisclosureLine;

    private static bool IsButton( DisplayNode node ) => node.Key.Owner.StartsWith( "recoveries:", StringComparison.Ordinal ) &&
                                                        node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton };

    private static SKBitmap Render( SkiaTextLayoutEngine text, InteractionController app, ImmutableArray<DisplayNode> nodes )
    {
        using var composer = new FrameComposer( text );
        var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport );

        return bitmap;
    }

    private static bool HasInk( SKBitmap image, SKBitmap without, Rect2 bounds )
    {
        for ( var y = ( int ) bounds.Top; y < ( int ) bounds.Bottom; y++ )
        {
            for ( var x = ( int ) bounds.Left; x < ( int ) bounds.Right; x++ )
            {
                if ( image.GetPixel( x, y ) != without.GetPixel( x, y ) )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void AssertButtonPainted( ImmutableArray<DisplayNode> frame, SKBitmap bitmap, SKBitmap background, string label )
    {
        var button = Assert.Single( frame, node => IsButton( node ) && node.Payload is WidgetVisual visual && visual.Label == label );

        Assert.InRange( button.Bounds.Left, 0, bitmap.Width );
        Assert.InRange( button.Bounds.Right, 0, bitmap.Width );
        Assert.InRange( button.Bounds.Top, 0, bitmap.Height );
        Assert.InRange( button.Bounds.Bottom, 0, bitmap.Height );
        Assert.True( HasInk( bitmap, background, button.Bounds ), label );
    }

    private static void Save( SKBitmap bitmap, string name )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
        }
    }
}
