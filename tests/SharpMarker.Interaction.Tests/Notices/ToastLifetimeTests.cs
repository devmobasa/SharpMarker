using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Tests;

public sealed class ToastLifetimeTests
{
    [Fact]
    public void EachStateAnswersEachEventAsTheTableSays( )
    {
        Assert.Equal( 2, typeof( ToastLifetime ).Assembly.GetTypes( ).Count( type => type.BaseType == typeof( ToastLifetime ) ) );
        Assert.Equal( 2, typeof( ToastEvent ).GetNestedTypes( System.Reflection.BindingFlags.NonPublic ).Length );

        ToastLifetime running = new ToastRunning( 123 );
        ToastLifetime paused = new ToastPaused( TimeSpan.FromSeconds( 2 ) );
        ToastEvent entered = new ToastEvent.Entered( TimeSpan.FromSeconds( 2 ) );
        ToastEvent left = new ToastEvent.Left( 123 );

        Assert.Equal( paused, ToastLifetime.After( running, entered ) );
        Assert.Equal( running, ToastLifetime.After( running, left ) );
        Assert.Equal( paused, ToastLifetime.After( paused, entered ) );
        Assert.Equal( running, ToastLifetime.After( paused, left ) );
    }
}
