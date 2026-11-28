using System.Text;
using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class SessionFileSettingsConfigTests
{
    [Fact]
    public void DefaultsKeepTheSavingSharpMarkerDidBeforeTheSettings( )
    {
        var session = new AppConfig( ).Normalize( ).Session;

        Assert.Equal( 5000, session.AutosaveIdleMs );
        Assert.Equal( 5000, session.AutosaveFailureBackoffMs );
        Assert.True( session.PersistHistory );
        Assert.True( session.RestoreToolState );
        Assert.Equal( 1, session.BackupRetention );
        Assert.Equal( SessionCompression.Off, session.Compress );
        Assert.Equal( 100, session.AutoCompressThresholdKb );
        Assert.Equal( 128, session.MaxFileSizeMb );
    }

    [Theory]
    [InlineData( 1000, 2500, false, false, 0, SessionCompression.Auto, 0, 1 )]
    [InlineData( 30_000, 60_000, true, false, 1, SessionCompression.On, 2048, 64 )]
    [InlineData( 3_600_000, 1000, false, true, 1, SessionCompression.Off, 131_072, 128 )]
    public void SessionFileSettingsRoundTripThroughTheSettingsFile( int idle, int backoff, bool history, bool tools, int backups,
        SessionCompression compress, int threshold, int cap )
    {
        var config = new AppConfig
        {
            Session = new( )
            {
                AutosaveIdleMs = idle,
                AutosaveFailureBackoffMs = backoff,
                PersistHistory = history,
                RestoreToolState = tools,
                BackupRetention = backups,
                Compress = compress,
                AutoCompressThresholdKb = threshold,
                MaxFileSizeMb = cap
            }
        };

        var json = ConfigurationStore.Format( config );
        using var document = JsonDocument.Parse( json );
        var session = document.RootElement.GetProperty( "session" );

        Assert.Equal( idle, session.GetProperty( "autosaveIdleMs" ).GetInt32( ) );
        Assert.Equal( backoff, session.GetProperty( "autosaveFailureBackoffMs" ).GetInt32( ) );
        Assert.Equal( history, session.GetProperty( "persistHistory" ).GetBoolean( ) );
        Assert.Equal( tools, session.GetProperty( "restoreToolState" ).GetBoolean( ) );
        Assert.Equal( backups, session.GetProperty( "backupRetention" ).GetInt32( ) );
        Assert.Equal( compress.ToString( ).ToLowerInvariant( ), session.GetProperty( "compress" ).GetString( ) );
        Assert.Equal( threshold, session.GetProperty( "autoCompressThresholdKb" ).GetInt32( ) );
        Assert.Equal( cap, session.GetProperty( "maxFileSizeMb" ).GetInt32( ) );
        var restored = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig );
        Assert.NotNull( restored );
        Assert.Equal( config.Session, restored.Normalize( ).Session );
    }

    [Fact]
    public void OutOfRangeValuesClampToWayscribersFloorsAndTheRootLimit( )
    {
        var session = new SessionConfig
        {
            AutosaveIdleMs = 10,
            AutosaveFailureBackoffMs = int.MaxValue,
            BackupRetention = 5,
            Compress = ( SessionCompression ) 9,
            AutoCompressThresholdKb = -1,
            MaxFileSizeMb = 4096
        }.Normalize( );

        Assert.Equal( 1000, session.AutosaveIdleMs );
        Assert.Equal( 3_600_000, session.AutosaveFailureBackoffMs );
        Assert.Equal( 1, session.BackupRetention );
        Assert.Equal( SessionCompression.Off, session.Compress );
        Assert.Equal( 0, session.AutoCompressThresholdKb );
        Assert.Equal( 128, session.MaxFileSizeMb );
        Assert.Equal( 1, new SessionConfig { MaxFileSizeMb = 0 }.Normalize( ).MaxFileSizeMb );
    }

    [Fact]
    public void AnUnknownCompressionIsReportedAndKeepsTheDefault( )
    {
        var result = ConfigReader.Read( Encoding.UTF8.GetBytes( """{"schemaVersion":1,"session":{"compress":"zip","backupRetention":0}}""" ) );

        Assert.NotNull( result.Value );
        Assert.Equal( SessionCompression.Off, result.Value.Session.Compress );
        Assert.Equal( 0, result.Value.Session.BackupRetention );
        Assert.Contains( result.Issues, issue => issue.Key == "session.compress" );
    }
}
