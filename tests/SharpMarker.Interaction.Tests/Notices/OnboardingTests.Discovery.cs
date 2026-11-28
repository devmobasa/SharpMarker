using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    [Theory]
    [InlineData( DiscoveryTip.Help, 2, "shortcuts" )]
    [InlineData( DiscoveryTip.CommandPalette, 3, "Search commands" )]
    [InlineData( DiscoveryTip.QuickAccess, 2, "quick-access" )]
    [InlineData( DiscoveryTip.StatusBar, 3, "status bar" )]
    [InlineData( DiscoveryTip.CanvasPopover, 5, "Canvas" )]
    [InlineData( DiscoveryTip.ZoomChip, 7, "zoom controls" )]
    public void DiscoveryWaitsForItsShowingAndExpiresAtThreeAppearances( DiscoveryTip tip, int showing, string expected )
    {
        var early = Discovery( tip, showing - 2 );
        Assert.Null( Tip( early ) );
        var current = Discovery( tip, showing - 1, count: 2 );
        Assert.Contains( expected, Tip( current ) );
        Assert.Equal( 3, Saved( current ).Discovery.Counts[tip] );

        current.Advance( 9000 );
        Assert.Null( Tip( current ) );
        BeginNextShowing( current );
        Assert.Null( Tip( current ) );

        var restored = Discovery( tip, showing, progress: Saved( current ).Discovery );
        Assert.Null( Tip( restored ) );
    }

    [Theory]
    [InlineData( DiscoveryTip.Help, 2 )]
    [InlineData( DiscoveryTip.CommandPalette, 3 )]
    [InlineData( DiscoveryTip.QuickAccess, 2 )]
    [InlineData( DiscoveryTip.StatusBar, 3 )]
    [InlineData( DiscoveryTip.CanvasPopover, 5 )]
    [InlineData( DiscoveryTip.ZoomChip, 7 )]
    public void GotItRemembersOnlyThatDiscoveryWhileDismissalAllowsTheNextShowing( DiscoveryTip tip, int showing )
    {
        var dismissed = Discovery( tip, showing - 1 );
        Click( dismissed, "shortcut-tip:label" );
        Assert.Null( Tip( dismissed ) );
        dismissed.Advance( 9000 );
        Assert.Null( Tip( dismissed ) );
        BeginNextShowing( dismissed );
        Assert.NotNull( Tip( dismissed ) );
        Assert.Equal( 2, Saved( dismissed ).Discovery.Counts[tip] );

        Click( dismissed, "shortcut-tip:got-it" );
        Assert.Contains( tip, Saved( dismissed ).Discovery.Learned );
        Assert.False( Saved( dismissed ).TipsAcknowledged );
        BeginNextShowing( dismissed );
        Assert.Null( Tip( dismissed ) );
    }

    [Fact]
    public void HiddenToolbarIsRemindedOnceEverAndNamesItsCurrentRestoreKey( )
    {
        var config = new AppConfig
        {
            Toolbar = new( ) { Visible = false },
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( "toolbar.toggle-toolbar" ), ["Ctrl+Alt+J"] )
        };
        var s = Discovery( DiscoveryTip.ToolbarHidden, 0, config: config );
        Assert.Contains( "Ctrl+Alt+J", Tip( s ) );
        s.Advance( 9000 );
        BeginNextShowing( s );
        Assert.Null( Tip( s ) );
        Assert.Equal( 1, Saved( s ).Discovery.Counts[DiscoveryTip.ToolbarHidden] );
    }

    [Fact]
    public void ADiscoveryWaitsForAModalOrStrokeAndTheExistingHintSwitchClosesIt( )
    {
        var modal = Scenario.Start( size: Screen ).Key( TestKeys.CtrlK );
        ConfigureDiscovery( modal, DiscoveryTip.Help, 1 );
        Assert.Null( Tip( modal ) );
        modal.Key( TestKeys.Escape );
        Assert.NotNull( Tip( modal ) );

        var drawing = Scenario.Start( size: Screen ).Press( 200, 500 );
        ConfigureDiscovery( drawing, DiscoveryTip.Help, 1 );
        Assert.Null( Tip( drawing ) );
        drawing.Move( 300, 550 ).Release( );
        Assert.NotNull( Tip( drawing ) );
        drawing.App.ApplyConfiguration( new AppConfig { Overlay = new( ) { OnboardingHints = false } } );
        Assert.Null( Tip( drawing ) );
    }

    [Theory]
    [InlineData( DiscoveryTip.StatusBar )]
    [InlineData( DiscoveryTip.CanvasPopover )]
    [InlineData( DiscoveryTip.ZoomChip )]
    public void DiscoveryDoesNotAdvertiseControlsThatAreHidden( DiscoveryTip tip )
    {
        var config = new AppConfig
        {
            Toolbar = new( ) { Display = ToolbarDisplay.Micro },
            Overlay = new( ) { ShowStatusBoard = false, ShowStatusPage = false, ShowZoomPill = false }
        };

        Assert.Null( Tip( Discovery( tip, 8, config: config ) ) );
    }

    [Theory]
    [InlineData( DiscoveryTip.Help, "F1" )]
    [InlineData( DiscoveryTip.CommandPalette, "Ctrl+K" )]
    [InlineData( DiscoveryTip.QuickAccess, "Menu" )]
    [InlineData( DiscoveryTip.QuickAccess, "radial" )]
    [InlineData( DiscoveryTip.StatusBar, "boards" )]
    [InlineData( DiscoveryTip.CanvasPopover, "canvas" )]
    [InlineData( DiscoveryTip.ZoomChip, "Ctrl+Alt+Equal" )]
    public void FeaturesUsedBeforeTheStoreArrivesAreRemembered( DiscoveryTip tip, string key )
    {
        var s = Scenario.Start( size: Screen );
        if ( tip == DiscoveryTip.ZoomChip )
        {
            s.Command( CommandNames.ZoomIn );
        }
        else if ( tip == DiscoveryTip.StatusBar )
        {
            s.Command( CommandNames.ToggleSceneList ).Key( TestKeys.Escape );
        }
        else if ( tip == DiscoveryTip.CanvasPopover )
        {
            s.App.OpenToolbarMenu( "canvas", new( 400, 50, 440, 84 ) );
            s.Key( TestKeys.Escape );
        }
        else if ( key == "radial" )
        {
            s.Command( CommandNames.ToggleRadialMenu ).Key( TestKeys.Escape );
        }
        else
        {
            s.Key( key ).Key( TestKeys.Escape );
        }

        ConfigureDiscovery( s, tip, 8 );

        Assert.Null( Tip( s ) );
        Assert.Contains( tip, Saved( s ).Discovery.Learned );
    }

    [Fact]
    public void DiscoveryNeverReplacesATipAndUnreadableProgressStaysQuiet( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, Discovery = new( ) { Sessions = 8 } } );
        Assert.Single( s.App.Build( ).Where( node => node.Key.Owner == "shortcut-tip:label" ) );
        s.Advance( 9000 );
        Assert.Single( s.App.Build( ).Where( node => node.Key.Owner == "shortcut-tip:label" ) );

        var unreadable = Scenario.Start( size: Screen, config: new( ) { Toolbar = new( ) { Visible = false } } );
        var failedRead = unreadable.App.ConfigureOnboarding( OnboardingDocument.Seen );
        Assert.Null( Tip( unreadable ) );
        Assert.Empty( failedRead.Effects.OfType<SaveOnboarding>( ) );
        unreadable.Command( CommandNames.ReplayTour ).Key( TestKeys.ShiftEscape );
        Assert.Empty( unreadable.Effects.OfType<SaveOnboarding>( ) );
    }

    [Fact]
    public void HiddenStartupDoesNotCountAndASkippedTourStillAllowsDiscovery( )
    {
        var s = Scenario.Start( size: Screen );
        var progress = new DiscoveryProgress
        {
            Sessions = 1,
            Learned = [.. Enum.GetValues<DiscoveryTip>( ).Where( tip => tip != DiscoveryTip.Help )]
        };
        var loaded = s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Skipped, Discovery = progress }, showing: false );
        Assert.Null( Tip( s ) );
        Assert.Empty( loaded.Effects.OfType<SaveOnboarding>( ) );

        s.Effects.AddRange( s.App.BeginOnboardingShowing( ).Effects );
        Assert.NotNull( Tip( s ) );
        Assert.Equal( 2, Saved( s ).Discovery.Sessions );
        s.Effects.AddRange( s.App.BeginOnboardingShowing( ).Effects );
        Assert.Equal( 2, Saved( s ).Discovery.Sessions );
    }

    private static Scenario Discovery( DiscoveryTip tip, int sessions, int count = 0, AppConfig? config = null, DiscoveryProgress? progress = null )
    {
        Session? session = null;
        if ( tip == DiscoveryTip.StatusBar )
        {
            session = Scenario
                .Start( size: Screen )
                .Command( CommandNames.ToggleWhiteboard ).Session;
        }

        var s = Scenario.Start( size: Screen, config: config, session: session );
        ConfigureDiscovery( s, tip, sessions, count, progress );

        return s;
    }

    private static void ConfigureDiscovery( Scenario s, DiscoveryTip tip, int sessions, int count = 0, DiscoveryProgress? progress = null )
    {
        progress ??= new( )
        {
            Sessions = sessions,
            Learned = [.. Enum.GetValues<DiscoveryTip>( ).Where( other => other != tip )],
            Counts = ImmutableDictionary<DiscoveryTip, int>.Empty.Add( tip, count )
        };
        var loaded = s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, Discovery = progress } );
        s.Effects.AddRange( loaded.Effects );
    }

    private static void BeginNextShowing( Scenario s )
    {
        s.Effects.AddRange( s.App.Suspend( ).Effects );
        s.Effects.AddRange( s.App.BeginOnboardingShowing( ).Effects );
    }
}
