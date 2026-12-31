using Wayscriber.Config;

namespace Wayscriber.Config.Tests;

public sealed class FontCatalogTests
{
    [Theory]
    [InlineData( FontCatalogIssueKind.NoFonts, "No installed fonts were found; using generic font fallbacks." )]
    [InlineData( FontCatalogIssueKind.Unavailable, "Font catalogue unavailable; using generic font fallbacks. external detail" )]
    public void CatalogueDiagnosticsKeepTheirInvariantText( FontCatalogIssueKind kind, string expected )
    {
        var fonts = new FontCatalog( [], issue: new FontCatalogIssue( kind, "external detail" ) );
        Assert.Equal( expected, fonts.Error );
    }

    [Fact]
    public void CatalogueNormalizesFamiliesAndSearchesAllTokensWithoutCase( )
    {
        var fonts = new FontCatalog( [new( " Test Sans " ), new( "test sans", true ), new( "Other Face" ), new( "" ), new( "Code, Mono", true )] );
        Assert.Equal( ["Code, Mono", "Monospace", "Other Face", "Sans", "Serif", "Test Sans"], fonts.Families.Select( family => family.Name ) );
        Assert.Equal( "Test Sans", fonts.Find( " TEST SANS " ) );
        Assert.Equal( "Test Sans", Assert.Single( fonts.Filter( "SANS test", monospace: true ) )
            .Name );

        Assert.Equal( "Code, Mono", Assert.Single( fonts.Filter( "code," ) )
            .Name );

        Assert.Empty( fonts.Filter( "not present" ) );
        Assert.Empty( fonts.Filter( "Other", monospace: true ) );
    }

    [Theory]
    [InlineData( "{\"drawing\":{\"fontCycle\":[\" Sans \",\"\",\"sans\",\"Serif\",\" SERIF \",\"Code, Mono\"]}}", "Sans|Serif|Code, Mono" )]
    [InlineData( "{\"drawing\":{\"fontCycle\":[]}}", "" )]
    [InlineData( "{}", "Sans|Monospace|Serif" )]
    public void CycleNormalizationPreservesOrderAndCommasAndAllowsAnEmptyList( string json, string expected )
    {
        var config = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( json ) ).Value!;

        Assert.Equal( expected, string.Join( '|', config.Drawing.FontCycle ) );
        var restored = ConfigReader.Read( ConfigReader.Write( config ) ).Value!;

        Assert.Equal( config.Drawing.FontCycle, restored.Drawing.FontCycle );
    }

    [Theory]
    [InlineData( "null" )]
    [InlineData( "42" )]
    [InlineData( "[\"Sans\",42]" )]
    public void InvalidCycleValuesAreTypedIssuesAndKeepTheDefault( string value )
    {
        var loaded = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( "{\"drawing\":{\"fontCycle\":" + value + "}}" ) );
        Assert.Contains( new SettingsIssue( "drawing.fontCycle", SettingsError.InvalidValue ), loaded.Issues );
        Assert.Equal( ["Sans", "Monospace", "Serif"], loaded.Value!.Drawing.FontCycle );
    }

    [Fact]
    public void UnknownConfiguredFontsAreReportedByKeyAndIndexAndRemainAuthored( )
    {
        var drawing = new DrawingConfig { FontFamily = "Missing", FontCycle = ["sAnS", "Missing cycle", "Code, Mono"] };
        var fonts = new FontCatalog( [new( "Code, Mono", true )] );
        Assert.Equal( [
            new SettingsIssue( "drawing.fontFamily", SettingsError.UnknownFont ),
            new SettingsIssue( "drawing.fontCycle.1", SettingsError.UnknownFont )
        ], fonts.Validate( drawing ) );

        Assert.Equal( "Missing", drawing.FontFamily );
        Assert.Equal( "Missing cycle", drawing.FontCycle[1] );
        var unavailable = new FontCatalog( [], "Unavailable" );
        Assert.Equal( [new SettingsIssue( "drawing.fontFamily", SettingsError.FontCatalogUnavailable )], unavailable.Validate( drawing ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task NativeCatalogueIsCachedAndAsyncConfigLoadsReportUnknownFontsWithoutDiscardingThem( )
    {
        var first = SystemFontCatalog.LoadAsync( );
        Assert.Same( first, SystemFontCatalog.LoadAsync( ) );
        var fonts = await first;
        Assert.Null( fonts.Error );
        Assert.True( fonts.Families.Length > 3, "Fontconfig must enumerate installed faces, beyond the three generic aliases." );
        Assert.Same( fonts, SystemFontCatalog.Ready );
        var root = Path.Combine( Path.GetTempPath( ), "sm-font-config-" +
                                                      Guid
                                                          .NewGuid( )
                                                          .ToString( "N" ) );

        try
        {
            var paths = new AppPaths( root, root, root );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, "{\"drawing\":{\"fontFamily\":\"Wayscriber missing test face\",\"fontCycle\":[\"Missing cycle face\"]}}" );
            var store = new ConfigurationStore( paths );
            var loaded = await store.LoadAsync( );
            Assert.False( loaded.HasFileError );
            Assert.Equal( ["drawing.fontFamily", "drawing.fontCycle.0"], loaded
                .Issues.Where( issue => issue.Error == SettingsError.UnknownFont )
                .Select( issue => issue.Key ) );

            Assert.Equal( "Wayscriber missing test face", loaded.Config.Drawing.FontFamily );
            Assert.True( store.SaveSnapshot( loaded )
                .Success );

            Assert.Equal( "Wayscriber missing test face", (await store.LoadAsync( )).Config.Drawing.FontFamily );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    [Fact]
    public async Task NonBlockingLoadReturnsConfigAndValidatesWhenFontsAreReady( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-font-nonblocking-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
            File.WriteAllText( store.WritePath, "{\"drawing\":{\"fontFamily\":\"Wayscriber missing nonblocking face\"}}" );

            var fonts = SystemFontCatalog.Ready;
            var loaded = await store.LoadAsync( waitForFonts: false );
            Assert.Equal( "Wayscriber missing nonblocking face", loaded.Config.Drawing.FontFamily );
            if ( fonts is not null )
            {
                // A test process on Windows registers no font loader, so its catalogue is ready but holds an error.
                var expected = fonts.Error is null ? SettingsError.UnknownFont : SettingsError.FontCatalogUnavailable;
                Assert.Contains( loaded.Issues, issue => issue.Key == "drawing.fontFamily" && issue.Error == expected );
            }

            var document = new ConfigurationDocument( store );
            await document.LoadAsync( waitForFonts: false );
            Assert.Equal( "Wayscriber missing nonblocking face", document.Config.Drawing.FontFamily );
            await document.LoadAsync( waitForFonts: true );
            Assert.Equal( "Wayscriber missing nonblocking face", document.Config.Drawing.FontFamily );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
