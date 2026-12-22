using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A tip near the top closes once it has shown for eight seconds; the time that a panel, a stroke or a hidden overlay covers it does not
/// count.
/// </summary>
public sealed class ShortcutTipTimeTests
{
    private static readonly Size2 Screen = new( 1000, 700 );

    /// <summary>Longer than a tip shows.</summary>
    private const int LongMs = 9000;

    private const int PartMs = 5000;

    [Fact]
    public void ATipUnderAPanelIsStillThereWhenThePanelCloses( )
    {
        var s = WithTip( ).Advance( PartMs );

        s.Key( TestKeys.CtrlK ).Advance( LongMs );
        Assert.False( IsShown( s ) );
        s.Key( TestKeys.Escape );

        Assert.True( IsShown( s ) );
        s.Advance( 2000 );
        Assert.True( IsShown( s ) );
        s.Advance( 1500 );
        Assert.False( IsShown( s ) );
    }

    [Fact]
    public void ATipIsStillThereAfterALongStroke( )
    {
        var s = WithTip( );

        s.Press( 400, 500 ).Move( 500, 560 ).Advance( LongMs ).Move( 600, 600 );
        Assert.False( IsShown( s ) );
        s.Release( ).Advance( PartMs );

        Assert.True( IsShown( s ) );
    }

    [Fact]
    public void ATipThatTheHiddenOverlayKeptGoesOnAndDoesNotComeTwice( )
    {
        var s = WithTip( );

        s.Effects.AddRange( s.App.Suspend( ).Effects );
        s.Advance( LongMs );
        s.Effects.AddRange( s.App.BeginOnboardingShowing( ).Effects );
        s.Advance( PartMs );

        Assert.True( IsShown( s ) );
        s.Advance( LongMs );
        Assert.False( IsShown( s ) );
        s.Advance( LongMs );
        Assert.False( IsShown( s ) );
    }

    private static Scenario WithTip( )
    {
        var progress = new DiscoveryProgress
        {
            Sessions = 1,
            Learned = [.. Enum.GetValues<DiscoveryTip>( ).Where( tip => tip != DiscoveryTip.Help )],
            Counts = ImmutableDictionary<DiscoveryTip, int>.Empty
        };
        var s = Scenario.Start( size: Screen );
        s.Effects.AddRange( s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, Discovery = progress } ).Effects );

        Assert.True( IsShown( s ) );

        return s;
    }

    private static bool IsShown( Scenario s ) => s.App.Build( ).Any( node => node.Key.Owner == "shortcut-tip:label" );
}
