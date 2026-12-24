using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

/// <summary>
/// Control requests drained together, before the owner applies the first, resolve against what is pending: a request that changes nothing
/// never cancels a pending show, a passthrough request behind a pending show decides passthrough for it, one behind a pending hide lets the
/// hide finish and then shows again in passthrough, and one before a showing's first frame is decided with that frame, after the startup
/// mode.
/// </summary>
[Collection( "Native overlay" )]
public sealed partial class DaemonControlTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData( new[] { "show", "show" }, false )]
    [InlineData( new[] { "passthrough", "show" }, true )]
    [InlineData( new[] { "show", "passthrough" }, true )]
    [InlineData( new[] { "passthrough", "passthrough" }, false )]
    [InlineData( new[] { "passthrough", "passthrough", "passthrough" }, true )]
    public void QueuedRequestsKeepThePendingShow( string[] requests, bool passthrough )
    {
        using var daemon = new Daemon( );

        foreach ( var request in requests )
        {
            daemon.Handle( request == "show" ? new ShowRequested( ) : new PassthroughRequested( ) );
        }

        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
        Assert.Equal( passthrough, daemon.Pending.Passthrough );
    }

    /// <summary>
    /// A toggle that hides the overlay, then a passthrough request: later controls resolve against the showing to come, with the usual
    /// toggle debounce. The hide still runs with all its cleanup, which ends Presenter mode here.
    /// </summary>
    [Theory]
    [InlineData( new string[] { }, true, true )]
    [InlineData( new[] { "show" }, true, true )]
    [InlineData( new[] { "passthrough", "show" }, true, false )]
    [InlineData( new[] { "show", "passthrough" }, true, false )]
    [InlineData( new[] { "toggle" }, false, false )]
    [InlineData( new[] { "debounced-toggle" }, true, true )]
    public void RequestsBehindAPendingHideKeepItsCleanupAndResolveAgainstTheReopening( string[] following, bool visible, bool passthrough )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Controller.Execute( CommandNames.TogglePresenterMode );
        var first = daemon.Overlay;

        var timestamp = TimeProvider.System.GetTimestamp( );
        daemon.Handle( new ToggleRequested( timestamp ) );
        daemon.Handle( new PassthroughRequested( ) );
        foreach ( var request in following )
        {
            daemon.Handle( request switch
            {
                "show" => new ShowRequested( ),
                "passthrough" => new PassthroughRequested( ),
                "toggle" => new ToggleRequested( timestamp + TimeProvider.System.TimestampFrequency ),
                "debounced-toggle" => new ToggleRequested( timestamp ),
                _ => throw new ArgumentOutOfRangeException( nameof( following ) )
            } );
        }

        daemon.ApplyLifecycle( );

        Assert.Equal( ChromeMode.None, daemon.Controller.State.ChromeMode );
        if ( !visible )
        {
            Assert.Null( daemon.Overlay );
            Assert.False( daemon.Controller.Passthrough );

            return;
        }

        Assert.NotNull( daemon.Overlay );
        Assert.NotSame( first, daemon.Overlay );
        daemon.PumpUntilShown( );
        Assert.Equal( passthrough, daemon.Controller.Passthrough );
    }

    /// <summary>
    /// A daemon started with <c>--mode transparent</c> over a scene left on a whiteboard, shown plainly, then asked for passthrough before its
    /// first frame: the frame applies the startup mode first, so passthrough starts on the live desktop instead of being refused.
    /// </summary>
    [Fact]
    public void APassthroughRequestBeforeTheFirstFrameIsDecidedAfterTheStartupMode( )
    {
        using var daemon = new Daemon( mode: "transparent" );
        daemon.Controller.Execute( CommandNames.ToggleWhiteboard );
        daemon.ShowThroughApplication( );
        Assert.False( Assert.IsType<ShowingState.Opening>( daemon.Showing.State ).Passthrough );

        daemon.Handle( new PassthroughRequested( ) );

        Assert.True( Assert.IsType<ShowingState.Opening>( daemon.Showing.State ).Passthrough );
        Assert.False( daemon.Controller.Passthrough );
        daemon.PumpUntilShown( );
        Assert.True( daemon.Controller.Passthrough );
    }
}
