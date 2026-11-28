using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HighlightRingSaveTests
{
    internal const int QuietMs = 500;

    [Fact]
    public void KeysRepeatsAndWheelSaveOnlyTheFinalRadiusAfterQuiet( )
    {
        var s = Highlight( );
        s.Key( "+" ).Advance( 300 ).Key( "+", repeat: true ).Scroll( 2 ).Advance( QuietMs - 1 );

        Assert.Equal( 80, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( TimeSpan.FromMilliseconds( 1 ), s.App.NextDelay( ) );

        s.Advance( 1 ).Advance( QuietMs );

        Assert.Equal( 80, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.ClickHighlight.Radius );
    }

    [Fact]
    public void AReversedBurstNeverSaves( )
    {
        var s = Highlight( ).Key( "+" ).Key( "-" ).Advance( QuietMs );

        Assert.Equal( 48, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleHighlightPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void LeavingHighlightFlushesAnUnfinishedBurst( string command )
    {
        var s = Highlight( ).Key( "+" );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Command( command );

        Assert.Equal( 56, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.ClickHighlight.Radius );
        s.Advance( QuietMs );
        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void HidingFlushesThePendingRadiusImmediately( )
    {
        var s = Highlight( ).Key( "+" );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        var save = Assert.Single( s.App.Suspend( ).Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 56, save.Config.ClickHighlight.Radius );
        s.Advance( QuietMs );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void QuittingFlushesThePendingRadiusImmediately( )
    {
        var s = Highlight( ).Key( "+" );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        var save = Assert.Single( s.App.PrepareShutdown( ).Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 56, save.Config.ClickHighlight.Radius );
        Assert.Empty( s.App.PrepareShutdown( ).Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void ASliderCommitFlushesOnlyTheCombinedFinalRadius( )
    {
        var s = Highlight( ).Key( "+" );
        var slider = Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:highlight-ring-size" );
        var track = Slider.CompactTrack( slider.Bounds );
        s.Press( track.Center.X, track.Top ).Move( track.Right, track.Top ).Advance( QuietMs );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        s.Release( );

        Assert.Equal( 160, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.ClickHighlight.Radius );
        s.Advance( QuietMs );
        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void AnotherConfigurationSaveIncludesThePendingRadiusInOneWrite( )
    {
        var s = Highlight( ).Key( "+" );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        var animation = s.App.State.Config.Overlay.AnimatePalette;

        s.Command( PaletteCommandNames.Landing );

        var save = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 56, save.Config.ClickHighlight.Radius );
        Assert.Equal( !animation, save.Config.Overlay.AnimatePalette );
        s.Advance( QuietMs );
        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void ASeparateToolbarSaveFlushesThePendingRadiusFirst( )
    {
        var s = Highlight( ).Key( "+" );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        var saved = s.App.ConfigureToolbar( s.App.State.Toolbar with { Pinned = true } );

        Assert.Collection( saved.Effects,
            effect => Assert.Equal( 56, Assert.IsType<SaveConfiguration>( effect ).Config.ClickHighlight.Radius ),
            effect => Assert.True( Assert.IsType<SaveToolbar>( effect ).Config.Pinned ) );
        s.Advance( QuietMs );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( 48, 56, 1 )]
    [InlineData( 56, 56, 0 )]
    [InlineData( 80, 80, 0 )]
    public void AReloadKeepsPendingStepsUnlessSettingsChangedTheRadius( float reloaded, float expected, int saves )
    {
        var s = Highlight( );
        var before = s.App.State.Config;
        s.Key( "+" ).Wait( QuietMs - 1 );

        var reload = s.App.ApplyConfiguration( before with { ClickHighlight = before.ClickHighlight with { Radius = reloaded } } );
        Assert.Empty( reload.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( expected, s.App.State.Config.ClickHighlight.Radius );
        s.Advance( 1 );

        Assert.Equal( saves, s.Effects.OfType<SaveConfiguration>( ).Count( ) );
    }

    [Fact]
    public void AReloadLeavesAnExpiredRingSaveForTheNextTick( )
    {
        var s = Highlight( );
        var before = s.App.State.Config;
        s.Key( "+" ).Wait( QuietMs );

        var reloaded = s.App.ApplyConfiguration( before with { Drawing = before.Drawing with { FontSize = 30 } } );

        Assert.Empty( reloaded.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s.Advance( 0 );

        var save = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( 56, save.Config.ClickHighlight.Radius );
        Assert.Equal( 30, save.Config.Drawing.FontSize );
    }

    private static Scenario Highlight( ) => Scenario.Start( size: new( 1280, 800 ) )
        .Move( 400, 300 )
        .Command( CommandNames.ToggleHighlightPointer );
}
