using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MonitorHelpTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void HelpAndQuickHelpDescribeTemporaryMonitorsOnlyWhenEnabled( bool quick, bool chinese )
    {
        var config = new AppConfig { Overlay = new( ) { UseSeveralMonitors = true, Monitors = new( ) { IncludeNew = true } } };
        var s = Scenario.Start( config, size: new( 1280, 1000 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        var caption = chinese ? "包含新显示器" : "Include new monitors";
        var action = chinese ? "连接期间加入共享画布" : "Join the shared canvas while connected";
        if ( !quick )
        {
            s.Text( caption );
        }

        Assert.Contains( Rows( s ), row => row.Label == caption && row.Detail == action );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { UseSeveralMonitors = false } } );
        Assert.DoesNotContain( Rows( s ), row => row.Label == caption );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { Monitors = new( ) } } );
        Assert.DoesNotContain( Rows( s ), row => row.Label == caption );
    }

    private static WidgetVisual[] Rows( Scenario s ) => s.App
        .Build( )
        .Where( node => node.Key.Owner == "help:row" )
        .Select( node => Assert.IsType<WidgetVisual>( node.Payload ) )
        .ToArray( );
}
