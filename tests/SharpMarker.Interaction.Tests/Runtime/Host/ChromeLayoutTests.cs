using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every panel, popup, picker, prompt and card is placed in one free area: clear of the toolbar as it is laid out now, refreshed before
/// it is read, of the status line, and of the delivery, toast or zoom band. A prompt no longer sits on a status line at the top,
/// Properties keeps clear of the zoom pill, and Properties moves out of the way in the same frame when a key brings back the whole toolbar.
/// </summary>
public sealed class ChromeLayoutTests
{
    public enum Placed
    {
        Prompt, Tour, Properties, RestoredToolbar
    }

    [Theory]
    [InlineData( Placed.Prompt )]
    [InlineData( Placed.Tour )]
    [InlineData( Placed.Properties )]
    [InlineData( Placed.RestoredToolbar )]
    public void PlacedChromeKeepsClearOfTheToolbarAndTheStatusLine( Placed placed )
    {
        var s = Open( placed );
        var frame = s.App.Build( );
        var shown = Nodes( frame, Owner( placed ) );
        var chrome = Nodes( frame, TestNodeNames.Toolbar )
            .Concat( Nodes( frame, TestNodeNames.Status ) )
            .Concat( Nodes( frame, TestNodeNames.ZoomPill ) )
            .ToArray( );

        Assert.NotEmpty( shown );
        Assert.Contains( chrome, node => node.Key.Owner.StartsWith( TestNodeNames.Status, StringComparison.Ordinal ) );
        foreach ( var node in shown )
        {
            foreach ( var other in chrome )
            {
                Assert.True( node.Bounds.Intersect( other.Bounds ) is not { IsEmpty: false }, $"{node.Key.Owner} {node.Bounds} covers {other.Key.Owner}" );
            }
        }
    }

    /// <summary>
    /// A prompt, the tour card or Properties on a selection with the toolbar docked at the bottom, the zoom pill above it and the status line
    /// at the top left; or Properties open while the toolbar is reduced to its Restore button, which Shift+F8 brings back whole.
    /// </summary>
    private static Scenario Open( Placed placed )
    {
        var still = Scenario.StillToolbar( );
        if ( placed == Placed.RestoredToolbar )
        {
            var micro = still with { Toolbar = still.Toolbar with { Display = ToolbarDisplay.Micro } };
            var s = GestureBoundaryAllocationTests
                .Start( 3, 1, micro )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectNextObject )
                .Command( CommandNames.OpenSelectionProperties );

            s.App.Build( );

            return s.Key( TestKeys.ShiftF8 );
        }

        var config = still with { Overlay = still.Overlay with { StatusBarPosition = BadgePosition.TopLeft }, Toolbar = still.Toolbar with { PositionY = 1 } };

        var docked = GestureBoundaryAllocationTests.Start( 3, 1, config );
        if ( placed == Placed.Properties )
        {
            return docked
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectNextObject )
                .Command( CommandNames.OpenSelectionProperties );
        }

        return docked.Command( placed == Placed.Prompt ? CommandNames.SaveStylePreset : CommandNames.ReplayTour );
    }

    private static string Owner( Placed placed ) => placed switch
    {
        Placed.Prompt => "preset-name",
        Placed.Tour => "tour",
        _ => "properties"
    };

    private static DisplayNode[] Nodes( IEnumerable<DisplayNode> frame, string owner ) =>
    [
        .. frame.Where( node => (node.Key.Owner == owner || node.Key.Owner.StartsWith( owner + ":", StringComparison.Ordinal )) && !node.Bounds.IsEmpty )
    ];
}
