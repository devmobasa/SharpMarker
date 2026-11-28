using System.Globalization;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Backups are named by local time, which repeats an hour when daylight saving time ends: a backup made in the hour's second pass is
/// named before those made in its first. Pruning keeps the four newest written before the new one, not the four latest named.
/// </summary>
public sealed partial class ConfigDocumentWriteTests
{
    private const string FirstPass = "first pass";

    [Fact]
    public void ABackupNamedEarlierAfterTheClockWentBackIsKeptAsTheNewest( )
    {
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}" );
        var directory = Path.GetDirectoryName( Paths.Config )!;
        var written = DateTime.UtcNow.AddHours( -1 );
        var named = DateTime.Now.AddHours( 1 );
        for ( var minute = 0; minute < 4; minute++ )
        {
            var stamp = named
                .AddMinutes( minute )
                .ToString( "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture );

            var path = Path.Combine( directory, "config.json." + stamp + ".bak" );
            File.WriteAllText( path, FirstPass );
            File.SetLastWriteTimeUtc( path, written.AddMinutes( minute ) );
        }

        SaveFontSize( store, 21 );
        var repeated = Assert.Single( Backups( ), path => File.ReadAllText( path ) != FirstPass );

        SaveFontSize( store, 22 );

        Assert.True( File.Exists( repeated ) );
        Assert.Equal( 5, Backups( ).Length );
        Assert.Equal( 3, Backups( ).Count( path => File.ReadAllText( path ) == FirstPass ) );
    }

    private static void SaveFontSize( ConfigurationStore store, int size )
    {
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = size } };

        Assert.True( store.Save( saved, loaded.Version ).Success );
    }
}
