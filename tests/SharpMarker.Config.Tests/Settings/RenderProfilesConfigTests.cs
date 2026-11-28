using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class RenderProfilesConfigTests
{
    [Theory]
    [InlineData( "#FF000    [Fact]", false )]
    [InlineData( "#FF    [Fact]    [Fact]    [Fact]    [Fact]", false )]
    [InlineData( "#FF000080", false )]
    [InlineData( "ＧＧ0000", false )]
    [InlineData( "#fF0000", true )]
    [InlineData( "0xFF0000", true )]
    [InlineData( "FF0000", true )]
    public void RgbRequiresExactlySixAsciiHexDigits( string color, bool valid )
    {
        Assert.Equal( valid, RenderProfileNames.TryRgb( color, out _ ) );
    }

    [Fact]
    public void BadProfilesAreReportedWithoutLosingUsableNeighbours( )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-profile-config-" ).FullName;
        try
        {
            var store = new ConfigurationStore( new AppPaths( Path.Combine( root, "state" ), Path.Combine( root, "config" ), root,
                Path.Combine( root, "data" ) ) );

            Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
            File.WriteAllText( store.WritePath, """
                {"renderProfiles":{"active":"missing","export":"profile","exportProfile":"unknown","profiles":[
                  {"id":" Ocean ","name":"Ocean","mappings":[{"from":"#ff0000","to":"0x0000FF"}]},
                  {"id":"ocean","name":"Duplicate"},
                  {"id":" PRINT ","name":"Reserved"},
                  {"id":"bad","name":"Bad colour","mappings":[{"from":"#ff000080","to":"blue"}]},
                  {"id":"fine","name":"Fine"}
                ]}}
                """ );

            var loaded = store.Load( );
            Assert.Equal( ["ocean", "fine"], loaded.Config.RenderProfiles.Profiles.Select( profile => profile.Id ) );
            Assert.Equal( "normal", loaded.Config.RenderProfiles.Active );
            Assert.Null( loaded.Config.RenderProfiles.ExportProfile );
            Assert.Contains( loaded.Issues, issue => issue.Key == "renderProfiles.profiles.1" && issue.Error == SettingsError.DuplicateKey );
            Assert.Contains( loaded.Issues, issue => issue.Key == "renderProfiles.profiles.2" && issue.Error == SettingsError.InvalidValue );
            Assert.Contains( loaded.Issues, issue => issue.Key == "renderProfiles.profiles.3" && issue.Error == SettingsError.InvalidValue );
            Assert.Contains( loaded.Issues, issue => issue.Key == "renderProfiles.active" );
            Assert.Contains( loaded.Issues, issue => issue.Key == "renderProfiles.exportProfile" );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    [Fact]
    public void EveryOptionAndMappingRoundTripsAndOldStartingValuesStillWork( )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { ColorProfile = ColorProfile.Print },
            RenderProfiles = new( )
            {
                Active = "ocean",
                ApplyToCanvas = false,
                ApplyToUi = true,
                Export = RenderProfileExport.Profile,
                ExportProfile = "print",
                Profiles = [new( ) { Id = "ocean", Name = "Ocean", Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }] }]
            }
        };

        var json = JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );
        var loaded = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!.Normalize( );
        Assert.Equal( "ocean", loaded.RenderProfiles.Active );
        Assert.False( loaded.RenderProfiles.ApplyToCanvas );
        Assert.True( loaded.RenderProfiles.ApplyToUi );
        Assert.Equal( RenderProfileExport.Profile, loaded.RenderProfiles.Export );
        Assert.Equal( "print", loaded.RenderProfiles.ExportProfile );
        Assert.Equal( "#0000FF", loaded.RenderProfiles.Profiles[0].Mappings[0].To );
        Assert.Equal( "print", new RenderProfilesConfig( ).StartingId( loaded.Overlay.ColorProfile ) );
        Assert.Contains( "\"export\": \"profile\"", json, StringComparison.Ordinal );
    }
}
