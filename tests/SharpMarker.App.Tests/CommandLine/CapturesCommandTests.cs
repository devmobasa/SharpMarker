using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Services.Capture;

namespace SharpMarker.App.Tests;

public sealed class CapturesCommandTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory( "sm-recent-captures-" );

    [Theory]
    [InlineData( "--captures", false )]
    [InlineData( "--captures show latest", true )]
    public void ParsesListingsAndLatest( string command, bool latest )
    {
        var options = LaunchOptions.Parse( [.. command.Split( ' ' ), "--json"] );

        Assert.True( options.Captures );
        Assert.True( options.Json );
        Assert.Equal( latest, options.LatestCapture );
    }

    [Theory]
    [InlineData( "--captures --active" )]
    [InlineData( "--captures show" )]
    [InlineData( "--captures show first" )]
    [InlineData( "--captures latest" )]
    public void RefusesOtherActionsAndUnknownSelectors( string command )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( command.Split( ' ' ) ) );
    }

    [Fact]
    public void ReadsMetadataWithTheDaemonClosed( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var path = Path.Combine( _folder.FullName, "capture.jpg" );
        File.WriteAllBytes( path, [1] );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, path, true, App: "Editor" ) );
        using var output = new StringWriter( );

        var exit = CapturesCommand.Run( LaunchOptions.Parse( ["--captures", "show", "latest", "--json"] ), paths, output, TextWriter.Null );

        Assert.Equal( CliExit.Done, exit );
        using var json = JsonDocument.Parse( output.ToString( ) );
        Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( path, json.RootElement.GetProperty( "image" ).GetString( ) );
        Assert.Equal( "Editor", json.RootElement.GetProperty( "app" ).GetString( ) );
        Assert.True( json.RootElement.GetProperty( "drawings" ).GetBoolean( ) );
    }

    [Fact]
    public void LatestWithoutAnyCapturesReturnsNotFound( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        using var output = new StringWriter( );

        var exit = CapturesCommand.Run( LaunchOptions.Parse( ["--captures", "show", "latest", "--json"] ), paths, output, TextWriter.Null );

        Assert.Equal( CliExit.NotFound, exit );
        using var json = JsonDocument.Parse( output.ToString( ) );
        Assert.Equal( "unavailable", json.RootElement.GetProperty( "code" ).GetString( ) );
    }

    [Fact]
    public void ListingAndLatestRoundTripTheWindowTitleAndKeepTheirBundleShapes( )
    {
        const string title = "窗口 \"说明\"\t第二列\n下一行";
        var paths = AppPaths.ForProfile( _folder.FullName );
        var image = Path.Combine( _folder.FullName, "image.png" );
        var marks = Path.Combine( _folder.FullName, "marks.json" );
        File.WriteAllBytes( image, [1] );
        File.WriteAllText( marks, """{"formatVersion":1,"marks":[{"number":1,"text":"Keep this note"}]}""" );
        var bundle = new CaptureBundle( _folder.FullName, image, marks, 1 );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, image, true, Window: title, Bundle: bundle ) );
        using var listing = new StringWriter( );
        using var latest = new StringWriter( );

        var listExit = CapturesCommand.Run( LaunchOptions.Parse( ["--captures", "--json"] ), paths, listing, TextWriter.Null );
        var latestExit = CapturesCommand.Run( LaunchOptions.Parse( ["--captures", "show", "latest", "--json"] ), paths, latest, TextWriter.Null );

        Assert.Equal( CliExit.Done, listExit );
        Assert.Equal( CliExit.Done, latestExit );
        using var listed = JsonDocument.Parse( listing.ToString( ) );
        var entry = Assert.Single( listed.RootElement.GetProperty( "captures" ).EnumerateArray( ) );
        var listedBundle = entry.GetProperty( "bundle" );
        Assert.Equal( 1, listed.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( title, entry.GetProperty( "window" ).GetString( ) );
        Assert.Equal( bundle.Bundle, listedBundle.GetProperty( "bundle" ).GetString( ) );
        Assert.Equal( image, listedBundle.GetProperty( "image" ).GetString( ) );
        Assert.Equal( marks, listedBundle.GetProperty( "marks" ).GetString( ) );
        Assert.Equal( 1, listedBundle.GetProperty( "markCount" ).GetInt32( ) );

        using var json = JsonDocument.Parse( latest.ToString( ) );
        Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( title, json.RootElement.GetProperty( "window" ).GetString( ) );
        Assert.Equal( bundle.Bundle, json.RootElement.GetProperty( "bundle" ).GetString( ) );
        Assert.Equal( image, json.RootElement.GetProperty( "image" ).GetString( ) );
        Assert.Equal( "Keep this note", json.RootElement.GetProperty( "marks" )[0].GetProperty( "text" ).GetString( ) );
    }

    [Theory]
    [InlineData( "broken" )]
    [InlineData( "[]" )]
    [InlineData( "{}" )]
    public void LatestReportsAnUnreadableBundleWithACode( string manifest )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var image = Path.Combine( _folder.FullName, "image.png" );
        var marks = Path.Combine( _folder.FullName, "marks.json" );
        File.WriteAllBytes( image, [1] );
        File.WriteAllText( marks, manifest );
        var bundle = new CaptureBundle( _folder.FullName, image, marks, 1 );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, image, true, Bundle: bundle ) );
        using var output = new StringWriter( );

        var exit = CapturesCommand.Run( LaunchOptions.Parse( ["--captures", "show", "latest", "--json"] ), paths, output, TextWriter.Null );

        Assert.Equal( CliExit.Failed, exit );
        using var json = JsonDocument.Parse( output.ToString( ) );
        Assert.Equal( "refused", json.RootElement.GetProperty( "code" ).GetString( ) );
    }

    [Fact]
    public void LatestRefusesAReplacedMarksFile( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var image = Path.Combine( _folder.FullName, "image.png" );
        var marks = Path.Combine( _folder.FullName, "marks.json" );
        var replacement = Path.Combine( _folder.FullName, "other.json" );
        File.WriteAllBytes( image, [1] );
        File.WriteAllText( marks, """{"formatVersion":1,"marks":[]}""" );
        File.WriteAllText( replacement, """{"formatVersion":1,"marks":[{"text":"unrelated text"}]}""" );
        var bundle = new CaptureBundle( _folder.FullName, image, marks, 0 );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, image, false, Bundle: bundle ) );
        File.Move( replacement, marks, overwrite: true );
        using var output = new StringWriter( );

        var exit = CapturesCommand.Run( LaunchOptions.Parse( ["--captures", "show", "latest", "--json"] ), paths, output, TextWriter.Null );

        Assert.Equal( CliExit.Failed, exit );
        Assert.DoesNotContain( "unrelated text", output.ToString( ) );
    }

    public void Dispose( ) => _folder.Delete( recursive: true );
}
