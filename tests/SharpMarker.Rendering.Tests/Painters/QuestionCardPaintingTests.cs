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
        var hints = frame.Where( IsMarkHint ).ToArray( );
        using var rendered = Render( text, app, frame );
        using var background = Render( text, app, [.. frame.Where( static node => !IsDisclosure( node ) && !IsMarkHint( node ) && !IsButton( node ) )] );
        var expected = chinese ? "点击编号可添加备注或调整顺序。按 N 添加备注。" : "Click a number to add a note or change its order. N adds a note.";
        Save( rendered, chinese ? "question-card-small-zh-CN.png" : "question-card-small-en.png" );

        Assert.True( warning.Length > 1 );
        Assert.True( hints.Length > 1 );
        AssertDetailPainted( text, ui, warning, rendered, background, ui.Capture.QuestionOriginalPixels );
        AssertDetailPainted( text, ui, hints, rendered, background, expected );

        AssertButtonPainted( frame, rendered, background, ui.Capture.QuestionSend );
        AssertButtonPainted( frame, rendered, background, ui.Capture.Cancel );
    }

    [Theory]
    [InlineData( false, true, "question-card-en.png", "Click a number to add a note or change its order. N adds a note." )]
    [InlineData( true, true, "question-card-zh-CN.png", "点击编号可添加备注或调整顺序。按 N 添加备注。" )]
    [InlineData( false, false, "question-card-numbers-off-en.png", "Select a mark and press N to add a note." )]
    [InlineData( true, false, "question-card-numbers-off-zh-CN.png", "选中标记后，按 N 添加备注。" )]
    public void TheMarkHintFitsOneLineWhenTheOutputIsWideEnough( bool chinese, bool showNumbers, string file, string hint )
    {
        const int WideWidth = 640;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = QuestionController( text, ui, Height, WideWidth, showNumbers );
        Assert.NotNull( app.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );

        var frame = app.Build( );
        var instruction = Assert.Single( frame, node => node.Payload is WidgetVisual visual && visual.Label == ui.Capture.QuestionInstructions );
        var row = Assert.Single( frame, IsMarkHint );
        using var rendered = Render( text, app, frame );
        using var background = Render( text, app, [.. frame.Where( static node => !IsMarkHint( node ) )] );
        Save( rendered, file );

        Assert.True( row.Bounds.Top >= instruction.Bounds.Bottom );
        AssertDetailPainted( text, ui, [row], rendered, background, hint );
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

    private static InteractionController QuestionController( SkiaTextLayoutEngine text, UiText ui, int height, int width = Width, bool showNumbers = true )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false }, Daemon = new( ) { ShowQuestionMarkNumbers = showNumbers } };

        return new( config, new ManualTimeProvider( ), text, new( width, height ), uiText: ui ) { DirectCapture = true };
    }

    private static bool IsDisclosure( DisplayNode node ) => node.Key.Owner == "recoveries:label" && node.Key.Local >= FirstDisclosureLine;

    private static bool IsMarkHint( DisplayNode node ) => node.Key.Owner == "recoveries:mark-hint";

    private static bool IsButton( DisplayNode node ) => node.Key.Owner.StartsWith( "recoveries:", StringComparison.Ordinal ) &&
                                                        node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton };

    private static SKBitmap Render( SkiaTextLayoutEngine text, InteractionController app, ImmutableArray<DisplayNode> nodes )
    {
        using var composer = new FrameComposer( text );
        var size = app.State.Viewport.Size;
        var bitmap = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport );

        return bitmap;
    }

    private static void AssertDetailPainted( SkiaTextLayoutEngine text, UiText ui, DisplayNode[] rows, SKBitmap bitmap, SKBitmap background, string expected )
    {
        var lines = rows.Select( node => Assert.IsType<WidgetVisual>( node.Payload ).Label );
        Assert.Equal( expected.Replace( " ", "" ), string.Concat( lines ).Replace( " ", "" ) );

        foreach ( var row in rows )
        {
            var label = Assert.IsType<WidgetVisual>( row.Payload ).Label;
            var measured = text.Layout( label, DetailFont, null, ui.Language ).Size.Width;

            Assert.True( measured <= row.Bounds.Width - 2 * DetailInset );
            Assert.True( HasInk( bitmap, background, row.Bounds ), label );
        }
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
