using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsTextRecognitionTests
{
    [Fact]
    public async Task AnExplicitEngineReadsOnlyTheSyntheticPngAndReportsMissingData( )
    {
        var path = Environment.GetEnvironmentVariable( "WAYSCRIBER_TEST_TESSERACT_PATH" );
        Assert.SkipWhen( path is null, "Set WAYSCRIBER_TEST_TESSERACT_PATH to a trusted local Tesseract executable." );
        var engine = WindowsTextRecognition.Create( path, AppContext.BaseDirectory );
        Assert.NotNull( engine );
        Assert.True( engine.HasLanguages( "eng" ) );
        Assert.False( engine.HasLanguages( "eng+model_not_installed" ) );

        using var bitmap = new SKBitmap( 850, 215 );
        using var canvas = new SKCanvas( bitmap );
        using var typeface = SKTypeface.FromFamilyName( "Arial" );
        using var font = new SKFont( typeface, 50 );
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black };
        canvas.Clear( SKColors.White );
        canvas.DrawText( "FIRST LINE 123", 32, 81, SKTextAlign.Left, font, paint );
        canvas.DrawText( "SECOND LINE 456", 32, 161, SKTextAlign.Left, font, paint );
        canvas.Flush( );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        var png = encoded.ToArray( );
        var stop = TestContext.Current.CancellationToken;

        var recognized = await engine.RecognizePngAsync( png, "eng", stop );
        Assert.Null( recognized.Failure );
        Assert.Equal( "FIRST LINE 123\nSECOND LINE 456", recognized.Text?.Replace( "\r\n", "\n", StringComparison.Ordinal ) );
        var missing = await engine.RecognizePngAsync( png, "eng+model_not_installed", stop );
        Assert.Equal( ScreenTextOutcome.LanguageMissing, missing.Failure );
        Assert.Null( missing.Text );
    }

    [Fact]
    public void AnExplicitEngineDoesNotResolveFromTheSearchPath( )
    {
        var relative = WindowsTextRecognition.Create( "tesseract.exe", AppContext.BaseDirectory );

        var backslashUnc = WindowsTextRecognition.Create( @"\\server\share\tesseract.exe", AppContext.BaseDirectory );

        var forwardSlashUnc = WindowsTextRecognition.Create( "//server/share/tesseract.exe", AppContext.BaseDirectory );

        Assert.Null( relative );
        Assert.Null( backslashUnc );
        Assert.Null( forwardSlashUnc );
    }

    [Fact]
    public void AnExistingEngineWithAForwardSlashUncPrefixIsRefused( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "The fixture uses a Unix file that is reachable through a double leading slash." );
        var directory = Directory.CreateTempSubdirectory( "sm-ocr-engine-" );
        try
        {
            var engine = Path.Combine( directory.FullName, "tesseract.exe" );
            File.WriteAllText( engine, "" );
            var unc = $"/{engine}";
            Assert.True( File.Exists( unc ) );

            var recognized = WindowsTextRecognition.Create( unc, directory.FullName );

            Assert.Null( recognized );
        }
        finally
        {
            directory.Delete( true );
        }
    }
}
