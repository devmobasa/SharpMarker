using System.Collections.Immutable;
using System.Text.Json;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Rendering;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed partial class QuestionMarkNumbersTests : IDisposable
{
    private const int Width = 1000;

    private const int Height = 720;

    private const string ScreenshotOutput = "WAYSCRIBER_SCREENSHOT_OUTPUT";

    private const string Prompt = "Which part should move?";

    private static readonly AssetId Desktop = new( new string( 'a', 64 ) );

    private static readonly Rect2 Selection = new( 260, 240, 650, 505 );

    private static readonly SKColor DesktopColor = new( 35, 44, 58 );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-question-badges-" );

    [Theory]
    [InlineData( 1, false )]
    [InlineData( 2, false )]
    [InlineData( 1.25f, true )]
    public void LiveNumbersMatchTheSavedImage( float scale, bool cropped )
    {
        var (s, question, desktop, png) = Open( scale, cropped );
        DrawThreeMarks( s );
        if ( cropped )
        {
            s.Press( 710, 350 ).Move( 775, 400 ).Release( );
        }

        // Reorder overlapping marks without changing the order in which they get numbers.
        s.Command( CommandNames.EnterSelectMode ).Press( 590, 393 ).Release( ).Command( CommandNames.SendSelectionToBack );
        s.Command( CommandNames.EnterRectangleMode );
        var nodes = s.App.Build( );
        var badgeNode = Assert.Single( nodes, node => node.Payload is QuestionMarksVisual );
        using var rendered = Render( s.App.State.Viewport with { Frozen = null }, [badgeNode], scale, png );
        if ( !cropped )
        {
            SaveScreenshot( s, nodes, scale, png );
        }

        var bundle = Submit( s, question, desktop );
        using var image = SKBitmap.Decode( bundle.Image );
        using var clean = SKBitmap.Decode( Path.Combine( bundle.Bundle, "image-clean.png" ) );
        var crop = Crop( s.App.State.Viewport, desktop, cropped );
        var opaquePixels = CompareBadgePixels( rendered, image, crop );

        Assert.True( opaquePixels > 600 );
        Assert.All( clean.Pixels, pixel => Assert.Equal( DesktopColor, pixel ) );
        Assert.Equal( 3, bundle.MarkCount );

        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var marks = manifest.RootElement.GetProperty( "marks" );
        Assert.False( manifest.RootElement.TryGetProperty( "unnumbered", out _ ) );
        Assert.Equal( [1, 2, 3], marks.EnumerateArray( ).Select( mark => mark.GetProperty( "number" ).GetInt32( ) ) );
        Assert.True( marks[0].GetProperty( "pixels" ).GetProperty( "left" ).GetSingle( ) <
                     marks[2].GetProperty( "pixels" ).GetProperty( "left" ).GetSingle( ) );
    }

    [Fact]
    public void UndoRedoEraseAndClearKeepTheVisibleNumbersConsecutive( )
    {
        var (s, _, _, png) = Open( 1 );
        DrawThreeMarks( s );
        using var initial = RenderBadges( s, png );

        s.Command( CommandNames.Undo );
        using var undone = RenderBadges( s, png );
        s.Command( CommandNames.Redo );
        using var redone = RenderBadges( s, png );
        s.Command( CommandNames.EnterObjectEraserMode ).Press( 442, 344 ).Release( );
        using var erased = RenderBadges( s, png );
        var remaining = s.Scene.Shapes.Length;

        Assert.Equal( initial.Pixels, redone.Pixels );
        Assert.NotEqual( initial.GetPixel( 572, 381 ), undone.GetPixel( 572, 381 ) );
        Assert.Equal( 2, remaining );
        Assert.NotEqual( initial.Pixels, erased.Pixels );
        AssertBadgesUseConsecutiveNumbers( s, png );

        s.Command( CommandNames.ClearCanvas );

        Assert.Empty( s.Scene.Shapes );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is QuestionMarksVisual );
    }

    [Fact]
    public void TurningOffLiveNumbersKeepsSavedNumbersAndOtherCapturesClean( )
    {
        var (s, question, desktop, png) = Open( 1 );
        DrawThreeMarks( s );
        var view = s.App.State.Viewport;
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, _ => png );
        using var target = new SKBitmap( Width, Height );
        composer.Render( target, s.App.Build( ), view );
        using var badges = RenderBadges( s, png );
        var point = FindOpaquePixel( badges );

        var visible = target.GetPixel( point.X, point.Y );
        using var inspection = SKBitmap.Decode( FrameInspection.Snapshot( s.App.Build( ), view, 1, _ => png ) );
        s.App.ApplyConfiguration( new AppConfig { Daemon = new( ) { ShowQuestionMarkNumbers = false } } );
        var hiddenNodes = s.App.Build( );
        composer.Render( target, hiddenNodes, view );
        var bundle = Submit( s, question, desktop );
        using var image = SKBitmap.Decode( bundle.Image );

        Assert.DoesNotContain( hiddenNodes, node => node.Payload is QuestionMarksVisual );
        Assert.Equal( badges.GetPixel( point.X, point.Y ), visible );
        Assert.Equal( visible, image.GetPixel( point.X, point.Y ) );
        Assert.Equal( DesktopColor, target.GetPixel( point.X, point.Y ) );
        Assert.Equal( DesktopColor, inspection.GetPixel( point.X, point.Y ) );
        Assert.Equal( 3, bundle.MarkCount );

        var answer = Assert.IsType<QuestionResult.Send>( question.Result );
        AssertCleanCaptureAndExport( answer, desktop, png, point );

        s.App.EndScreenQuestion( question );
        s.Press( 310, 255 ).Move( 370, 310 ).Release( );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is QuestionMarksVisual );
    }

    private static void AssertCleanCaptureAndExport( QuestionResult.Send answer, RasterPixels desktop, byte[] png, SKPointI point )
    {
        var session = answer.Snapshot;
        ReadOnlyMemory<byte>? Read( AssetId asset ) => asset == Desktop ? png : null;

        var stop = TestContext.Current.CancellationToken;
        var review = RegionReviewPreparation.Prepare( desktop, session, answer.View, new( 0, 0, Width, Height ), Read, true, stop );
        Assert.NotNull( review.Region?.Drawings );
        using var screenshot = SKBitmap.Decode( review.Region.Drawings.Png.ToArray( ) );
        using var export = SKBitmap.Decode( DocumentRaster.Render( session.Document.Active, Backdrop.Live, answer.View with { Frozen = null },
            Width, Height, Read, _ => null, stop: stop ) );

        Assert.Equal( DesktopColor, screenshot.GetPixel( point.X, point.Y ) );
        Assert.Equal( 0, export.GetPixel( point.X, point.Y ).Alpha );
    }

    private static void AssertBadgesUseConsecutiveNumbers( Scenario s, byte[] png )
    {
        var node = Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual );
        var visual = Assert.IsType<QuestionMarksVisual>( node.Payload );
        var scene = s.Scene;
        var crop = new PixelCrop( 0, 0, Width, Height );
        var marks = CaptureBundleMarks.Read( scene, s.Session.Document, visual.View, Affine2.Identity, crop, visual.DrawingOrder,
            TestContext.Current.CancellationToken, hideObscuredDetails: false, UiText.English.Capture.HiddenText );

        using var actual = Render( visual.View with { Frozen = null }, [node], 1, png );
        using var transparent = new SKBitmap( Width, Height );
        using var bytes = transparent.Encode( SKEncodedImageFormat.Png, 100 );
        using var expected = SKBitmap.Decode( CaptureBundleMarks.NumberedImage( bytes.ToArray( ), marks, 1, TestContext.Current.CancellationToken ) );

        Assert.Equal( [1, 2], marks.Select( mark => mark.Number ) );
        Assert.Equal( expected.Pixels, actual.Pixels );
    }

    private static int CompareBadgePixels( SKBitmap overlay, SKBitmap saved, PixelCrop crop )
    {
        var opaque = 0;
        for ( var y = 0; y < saved.Height; y++ )
        {
            for ( var x = 0; x < saved.Width; x++ )
            {
                var pixel = overlay.GetPixel( x + crop.Left, y + crop.Top );
                if ( pixel.Alpha == byte.MaxValue )
                {
                    Assert.Equal( pixel, saved.GetPixel( x, y ) );
                    opaque++;
                }
            }
        }

        return opaque;
    }

    private static SKPointI FindOpaquePixel( SKBitmap bitmap )
    {
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            for ( var x = 0; x < bitmap.Width; x++ )
            {
                if ( bitmap.GetPixel( x, y ).Alpha == byte.MaxValue )
                {
                    return new( x, y );
                }
            }
        }

        throw new InvalidOperationException( "The question frame has no badge pixels." );
    }

    private static PixelCrop Crop( Viewport view, RasterPixels desktop, bool cropped )
    {
        var scale = Affine2.Scale( desktop.Width / view.Size.Width, desktop.Height / view.Size.Height );

        return PixelCrop.InViewport( view.Size, desktop.Width, desktop.Height, cropped ? Selection : null, scale )!.Value;
    }

    private static (Scenario Scenario, ScreenQuestion Question, RasterPixels Desktop, byte[] Png) Open( float scale, bool cropped = false,
        UiText? text = null, ITextLayoutEngine? textLayout = null )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( Width, Height ), uiText: text, textLayout: textLayout );
        s.App.DirectCapture = true;
        var target = cropped ? QuestionTarget.Region : QuestionTarget.Screen;
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( Prompt, target, ExternalCommandOrigin.Cli ) );
        var capture = Assert.Single( question.Opening.Effects.OfType<CaptureBackground>( ) );
        var desktop = FakeDesktopCapture.Solid( ( int ) (Width * scale), ( int ) (Height * scale), DesktopColor.Blue, DesktopColor.Green, DesktopColor.Red );
        var png = CapturePixels.Png( desktop );
        Assert.NotNull( png );
        var background = new FrozenBackground( Desktop, true ) { PixelSize = new( desktop.Width, desktop.Height ) };
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, background, png ) );
        if ( cropped )
        {
            s.Press( Selection.Left, Selection.Top ).Move( Selection.Right, Selection.Bottom ).Release( );
        }

        return (s, question, desktop, png);
    }

    private static void DrawThreeMarks( Scenario s )
    {
        s.Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetColorYellow )
            .Press( 308, 255 )
            .Move( 443, 344 )
            .Release( )
            .Command( CommandNames.SetColorBlue )
            .Press( 315, 263 )
            .Move( 420, 329 )
            .Release( )
            .Command( CommandNames.SetColorGreen )
            .Press( 580, 393 )
            .Move( 637, 460 )
            .Release( );

        Assert.Equal( 3, s.Scene.Shapes.Length );
    }

    private static SKBitmap RenderBadges( Scenario s, byte[] png )
    {
        var node = Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual );

        return Render( s.App.State.Viewport with { Frozen = null }, [node], 1, png );
    }

    private static SKBitmap Render( Viewport view, ImmutableArray<DisplayNode> nodes, float scale, byte[] png )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, _ => png );
        // The overlay paints BGRA on every system, and so does the saved image. The default byte order is RGBA on macOS, where Skia rounds a
        // blended edge one level differently.
        var bitmap = new SKBitmap( ( int ) (Width * scale), ( int ) (Height * scale), SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, view, scale, forceFull: true );

        return bitmap;
    }

    private static void SaveScreenshot( Scenario s, ImmutableArray<DisplayNode> nodes, float scale, byte[] png )
    {
        if ( Environment.GetEnvironmentVariable( ScreenshotOutput ) is not { Length: > 0 } folder )
        {
            return;
        }

        using var bitmap = Render( s.App.State.Viewport, nodes, scale, png );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        Directory.CreateDirectory( folder );
        var name = FormattableString.Invariant( $"question-live-mark-numbers-{scale}x.png" );
        File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
    }

    private CaptureBundle Submit( Scenario s, ScreenQuestion question, RasterPixels desktop )
    {
        s.Key( TestKeys.Enter );
        var answer = Assert.IsType<QuestionResult.Send>( question.Result );
        var captures = Path.Combine( _root.FullName, "shots" );

        return new CaptureBundleWriter( DateTimeOffset.UnixEpoch ).Save( captures, Prompt, desktop, answer.Snapshot, answer.View, answer.Region, _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken, drawingOrder: answer.DrawingOrder );
    }

    public void Dispose( ) => _root.Delete( recursive: true );
}
