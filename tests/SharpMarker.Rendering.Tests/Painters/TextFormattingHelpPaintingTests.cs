using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class TextFormattingHelpPaintingTests
{
    private const int Width = 1000;

    private const int Height = 1000;

    private const float TypingColumnFraction = 0.65f;

    private const float TextInset = 16;

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void TypingShortcutsFitBothHelpFormsInBothLanguages( bool chinese, bool quick )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = new InteractionController( new( ), new ManualTimeProvider( ), text, new( Width, Height ), uiText: ui );
        app.Execute( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        var frame = app.Build( );
        var node = Assert.Single( frame, node => node.Payload is WidgetVisual { Kind: WidgetKind.HelpTyping, Label.Length: > 0 } );
        var row = Assert.IsType<WidgetVisual>( node.Payload );
        var gesture = text.Layout( row.Label, new( "Sans", 13 ), null, ui.Language );
        Assert.True( gesture.Size.Width <= node.Bounds.Width * TypingColumnFraction - TextInset );
        var action = text.Layout( row.Detail!, new( "Sans", 11 ), node.Bounds.Width * (1 - TypingColumnFraction) - TextInset, ui.Language );
        Assert.True( action.Size.Height <= node.Bounds.Height );
        Assert.Contains( frame, node => node.Payload is WidgetVisual { Kind: WidgetKind.HelpTyping, Label.Length: 0 } );
        using var composer = FrameComposer.ForController( app, _ => null, stop: TestContext.Current.CancellationToken );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, frame, app.State.Viewport );
        Directory.CreateDirectory( TextWeightRenderNames.Directory );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        using var output = File.Create( Path.Combine( TextWeightRenderNames.Directory, $"help-{ui.Language}-{quick}.png" ) );
        encoded.SaveTo( output );
    }
}
