using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class TabletConfigTests
{
    [Theory]
    [InlineData( -1, 5 )]
    [InlineData( 5, 5 )]
    [InlineData( 25, 25 )]
    [InlineData( 100, 100 )]
    [InlineData( 101, 100 )]
    public void MinimumWidthNormalizesToItsPercentageRange( int authored, int expected )
    {
        var config = new AppConfig { Tablet = new( ) { MinimumWidth = authored } }.Normalize( );

        Assert.Equal( expected, config.Tablet.MinimumWidth );
        Assert.True( config.Tablet.Pressure );
        Assert.False( config.Tablet.IsEnabled );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SavingUnrelatedSettingsPreservesTheTabletChoiceIncludingUntouchedNull( bool? choice )
    {
        var root = Directory.CreateTempSubdirectory( "sm-tablet-settings-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Tablet = config.Tablet with { Enabled = true } } );
            Assert.True( await document.SaveAsync( ) );
            document.Update( config => config with
            {
                Tablet = config.Tablet with { Enabled = choice },
                Overlay = config.Overlay with { ShowStatusBar = false }
            } );

            Assert.True( await document.SaveAsync( ) );
            var saved = await File.ReadAllTextAsync( paths.Config, TestContext.Current.CancellationToken );
            using var json = JsonDocument.Parse( saved );
            var tablet = json.RootElement.GetProperty( "tablet" );
            var value = tablet.GetProperty( "enabled" );
            Assert.False( tablet.TryGetProperty( "isEnabled", out _ ) );
            if ( choice.HasValue )
            {
                Assert.Equal( choice.Value, value.GetBoolean( ) );
            }
            else
            {
                Assert.Equal( JsonValueKind.Null, value.ValueKind );
            }

            var loaded = new ConfigurationDocument( new( paths ) );
            await loaded.LoadAsync( );
            Assert.Equal( choice, loaded.Config.Tablet.Enabled );
            Assert.Equal( choice == true, loaded.Config.Tablet.IsEnabled );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
