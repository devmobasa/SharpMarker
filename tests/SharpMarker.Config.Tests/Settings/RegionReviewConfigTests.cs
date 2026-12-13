using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class RegionReviewConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-region-review-" ).FullName;

    [Theory]
    [InlineData( "{}" )]
    [InlineData( """{"screenshotDirectory":" ", "filenameTemplate":" ", "pdfFilenameTemplate":" ", "format":" ", "ocrLanguages":" "}""" )]
    public void MissingAndBlankCaptureValuesUseTheSameDefaults( string section )
    {
        var store = new ConfigurationStore( AppPaths.ForProfile( _root ) );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, $"{{\"capture\":{section}}}" );

        var capture = store.Load( ).Config.Capture;

        Assert.Equal( "~/Pictures", capture.ScreenshotDirectory );
        Assert.Equal( "screenshot_%Y-%m-%d_%H%M%S", capture.FilenameTemplate );
        Assert.Equal( "{scene}_%Y-%m-%d_%H%M%S", capture.PdfFilenameTemplate );
        Assert.Equal( "png", capture.Format );
        Assert.Equal( "eng", capture.OcrLanguages );
    }

    [Theory]
    [InlineData( "{}", true, true, 0 )]
    [InlineData( "{\"regionReview\":true,\"includeDrawings\":true}", true, true, 0 )]
    [InlineData( "{\"regionReview\":false,\"includeDrawings\":false}", false, false, 0 )]
    [InlineData( "{\"regionReview\":\"true\",\"includeDrawings\":1}", true, true, 2 )]
    [InlineData( "{\"regionReview\":null,\"includeDrawings\":null}", true, true, 2 )]
    public void ReviewSettingsAreTypedRecoverIndependentlyAndRoundTrip( string section, bool review, bool drawings, int issues )
    {
        var store = new ConfigurationStore( new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root,
            Path.Combine( _root, "data" ) ) );

        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"capture\":" + section + "}" );
        var loaded = store.Load( );
        Assert.Equal( issues, loaded.Issues.Length );
        Assert.Equal( (review, drawings), (loaded.Config.Capture.RegionReview, loaded.Config.Capture.IncludeDrawings) );
        Assert.True( store.SaveSnapshot( loaded )
            .Success );

        var reloaded = store.Load( );
        Assert.Empty( reloaded.Issues );
        Assert.Equal( (review, drawings), (reloaded.Config.Capture.RegionReview, reloaded.Config.Capture.IncludeDrawings) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
