using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MessageTimingTests
{
    [Theory]
    [InlineData( 3L )]
    [InlineData( 10000000L )]
    public void NoticeExpiryUsesTheClockFrequency( long frequency )
    {
        var time = new ManualTimeProvider( timestamp: 500, frequency: frequency );
        var app = new InteractionController( new( ) { Overlay = new( ) { NoticeMs = 2000 } }, time, new TestTextLayout( ), new( 800, 600 ) );
        app.Tell( "Info" );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );

        Assert.Equal( "Info", app.State.Notices.Text );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        Assert.Null( app.State.Notices.Text );
    }

    [Fact]
    public void InfoUsesTheLiveConfiguredLifetime( )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { NoticeMs = 2000 } } );
        s.App.Tell( "Info" );
        s.Advance( 1999 );
        Assert.Equal( "Info", s.App.State.Notices.Text );
        s.Advance( 1 );
        Assert.Null( s.App.State.Notices.Text );

        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = s.App.State.Config.Overlay with { NoticeMs = 3000 } } );
        s.App.Tell( "Reloaded" );
        s.Advance( 2999 );
        Assert.Equal( "Reloaded", s.App.State.Notices.Text );
        s.Advance( 1 );
        Assert.Null( s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ResultLifetimePausesOnHoverOnlyWhenConfigured( bool pause )
    {
        var config = new AppConfig { Overlay = new( ) { ToastMs = 3000, ToastPauseOnHover = pause } };
        var s = Scenario.Start( config ).Command( CommandNames.NewScene ).Command( CommandNames.DeleteScene );
        s.Advance( 1000 );
        var toast = s.App.Build( ).Single( node => node.Key.Owner == "page-deleted" );
        s.Move( toast.Bounds.Center.X, toast.Bounds.Center.Y );
        s.Advance( 10000 );

        Assert.Equal( pause, s.Surfaces.Contains( "page-deleted" ) );
        if ( pause )
        {
            s.Move( 300, 300 ).Advance( 1999 );
            Assert.Contains( "page-deleted", s.Surfaces );
            s.Advance( 1 );
            Assert.DoesNotContain( "page-deleted", s.Surfaces );
        }
    }
}
