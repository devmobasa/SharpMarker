using System.Collections.Immutable;
using System.Runtime.InteropServices;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class NativeTextRecognitionTests
{
    [Theory]
    [InlineData( "eng", "en-US" )]
    [InlineData( "eng+deu+eng", "en-US,de-DE" )]
    [InlineData( "chi_sim+chi_tra+jpn+kor", "zh-Hans,zh-Hant,ja-JP,ko-KR" )]
    [InlineData( "fra+spa+ita+por", "fr-FR,es-ES,it-IT,pt-BR" )]
    [InlineData( "rus+ukr+vie", "ru-RU,uk-UA,vi-VT" )]
    public void SharedLanguageIdsMapExplicitlyInPreferenceOrder( string shared, string expected )
    {
        Assert.True( MacRecognitionLanguages.TryMap( shared, out var mapped ) );
        Assert.Equal( expected.Split( ',' ), mapped );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "eng+unknown" )]
    [InlineData( "eng++deu" )]
    [InlineData( "en-US" )]
    public void UnknownLanguageRefusesTheWholeRequest( string shared )
    {
        Assert.False( MacRecognitionLanguages.TryMap( shared, out var mapped ) );
        Assert.Empty( mapped );
    }

    [Fact]
    public void RuntimeSupportMustContainEveryMappedLanguage( )
    {
        Assert.True( MacRecognitionLanguages.AreSupported( ["en-US", "de-DE"], ["de-DE", "en-US", "fr-FR"] ) );
        Assert.False( MacRecognitionLanguages.AreSupported( ["en-US", "de-DE"], ["en-US"] ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task NativeVisionReadsSyntheticPixelsAndBlankImages( bool blank )
    {
        RequireMac( );
        RequireNativeCompute( );
        var png = Image( blank );
        var result = await new MacVisionTextRecognizer( ).RecognizeAsync( png, "eng+deu", CancellationToken.None );

        Assert.Equal( MacTextRecognitionFailure.None, result.Failure );
        Assert.Equal( blank ? "" : "SharpMarker\nHello 123", result.Text );
    }

    [Fact]
    public async Task NativeFailureAndCancellationAreContainedWithoutDesktopServices( )
    {
        RequireMac( );
        var recognizer = new MacVisionTextRecognizer( );
        var missing = await recognizer.RecognizeAsync( Image( true ), "eng+unknown", CancellationToken.None );
        Assert.Equal( MacTextRecognitionFailure.LanguageUnavailable, missing.Failure );
        var damaged = await recognizer.RecognizeAsync( [0, 1, 2], "eng", CancellationToken.None );
        Assert.Equal( MacTextRecognitionFailure.Failed, damaged.Failure );

        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => recognizer.RecognizeAsync( Image( true ), "eng", stop.Token ) );
    }

    private static ImmutableArray<byte> Image( bool blank )
    {
        using var bitmap = new SKBitmap( ImageWidth, ImageHeight );
        using var canvas = new SKCanvas( bitmap );
        canvas.Clear( SKColors.White );
        if ( !blank )
        {
            using var typeface = SKTypeface.FromFamilyName( "Helvetica" );
            using var font = new SKFont( typeface, FontPixels );
            using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
            canvas.DrawText( "SharpMarker", TextLeft, FirstBaseline, SKTextAlign.Left, font, paint );
            canvas.DrawText( "Hello 123", TextLeft, SecondBaseline, SKTextAlign.Left, font, paint );
        }

        using var image = SKImage.FromBitmap( bitmap );
        using var data = image.Encode( );

        return data
            .ToArray( )
            .ToImmutableArray( );
    }

    private static void RequireMac( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "Apple Vision requires macOS." );
        }
    }

    private static void RequireNativeCompute( )
    {
        var device = CreateMetalDevice( );
        if ( device == 0 )
        {
            Assert.Skip( "No native Metal compute device is exposed. Vision fidelity requires a normal macOS session." );
        }

        ReleaseObject( device, RegisterSelector( "release" ) );
    }

    private const int ImageWidth = 800;

    private const int ImageHeight = 240;

    private const int FontPixels = 48;

    private const int TextLeft = 30;

    private const int FirstBaseline = 80;

    private const int SecondBaseline = 170;

    [LibraryImport( "/System/Library/Frameworks/Metal.framework/Metal", EntryPoint = "MTLCreateSystemDefaultDevice" )]
    private static partial nint CreateMetalDevice( );

    [LibraryImport( "/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend" )]
    private static partial void ReleaseObject( nint value, nint selector );

    [LibraryImport( "/usr/lib/libobjc.A.dylib", EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint RegisterSelector( string value );
}
