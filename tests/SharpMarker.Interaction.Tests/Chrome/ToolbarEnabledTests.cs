using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Whether the full toolbar or its compact strip shows is the configuration's <c>toolbar.enabled</c>, which nothing in the overlay changes.
/// A restored toolbar preference that says otherwise, as a hand-edited preferences file can, does not decide it, so the toolbar agrees
/// with the status line's hint and the commands, which read the configuration.
/// </summary>
public sealed class ToolbarEnabledTests
{
    [Fact]
    public void ARestoredToolbarThatTurnsTheToolbarOffKeepsTheConfiguredToolbar( )
    {
        var s = Scenario.Start( );

        s.App.ConfigureToolbar( s.App.State.Config.Toolbar with { Enabled = false } );

        Assert.True( HasStyleRow( s ) );
    }

    [Fact]
    public void ARestoredToolbarThatTurnsTheToolbarOnKeepsTheConfiguredStrip( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Enabled = false } } );

        s.App.ConfigureToolbar( s.App.State.Config.Toolbar with { Enabled = true } );

        Assert.False( HasStyleRow( s ) );
    }

    /// <summary>The full toolbar's style row has the width slider; the compact strip has no slider.</summary>
    private static bool HasStyleRow( Scenario s ) => s
        .App.Build( )
        .Any( node => node.Payload is WidgetVisual { Kind: WidgetKind.Slider } );
}
