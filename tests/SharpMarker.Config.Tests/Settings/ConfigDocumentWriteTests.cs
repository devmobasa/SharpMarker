using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed partial class ConfigDocumentWriteTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-config-document-" ).FullName;

    private AppPaths Paths => new( _root + "/state", _root + "/config", _root, _root + "/data" );

    private ConfigurationStore Authored( string text, FileOperations? files = null )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( Paths.Config )! );
        File.WriteAllText( Paths.Config, text );

        return new( Paths, files: files );
    }

    [Fact]
    public void OneSettingChangesOnlyItsValueBytes( )
    {
        const string original = """
                                // Keep my layout, including the order.
                                {
                                    "future": { "opaque": [1, 2, 3] },
                                    /* The pen's settings. */
                                    "drawing": {
                                        "custom": "untouched",
                                        "fontSize": 20, // Size in pixels.
                                    },
                                    "session": { "save": true },
                                }
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( original.Replace( "\"fontSize\": 20", "\"fontSize\": 32" ), File.ReadAllText( Paths.Config ) );
    }

    [Fact]
    public void ASchemaLineAtTheTopIsNoIssueAndStaysOnASave( )
    {
        const string original = """
                                {
                                    "$schema": "./config.schema.json",
                                    "drawing": { "fontSize": 20 }
                                }
                                """;
        var store = Authored( original );
        var loaded = store.Load( );

        Assert.Empty( loaded.Issues );

        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );

        Assert.Equal( original.Replace( "20", "32" ), File.ReadAllText( Paths.Config ) );
    }

    [Fact]
    public void ASchemaLineInsideASectionIsAnUnknownKey( )
    {
        var loaded = Authored( """{ "drawing": { "$schema": "x" } }""" ).Load( );

        var issue = Assert.Single( loaded.Issues );
        Assert.Equal( ("drawing.$schema", SettingsError.UnknownKey), (issue.Key, issue.Error) );
    }

    [Fact]
    public void UnchangedAuthoredBytesPublishNothingAndKeepTheirVersion( )
    {
        const string original = "{ /* keep */ \"drawing\": { \"fontSize\":20 }, \"future\":true, }";
        var writes = 0;
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                writes++;
                durable.WriteNewFile( path, write );
            }
        };
        var store = Authored( original, files );
        var loaded = store.Load( );
        var result = store.SaveSnapshot( loaded );
        Assert.True( result.Success );
        Assert.Equal( loaded.Version, result.Version );
        Assert.Equal( 0, writes );
        Assert.Equal( original, File.ReadAllText( Paths.Config ) );
        Assert.Empty( Directory.GetFiles( Path.GetDirectoryName( Paths.Config )!, "*.bak" ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
