using SharpMarker.Config;
using SharpMarker.Interaction.Input;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class ResultSettingsTests
{
    [Fact]
    public void ARejectedUpdateValueOpensThatFieldInsteadOfTheGeneralSettingsPage( )
    {
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
            File.WriteAllText( store.WritePath, """{"daemon":{"updateCheckHours":"broken"}}""" ) );
        daemon.CheckUpdates( manual: true );
        Assert.False( daemon.Desktop.CheckingUpdates );
        var at = daemon.Controller.Build( ).Single( node => node.Payload is WidgetVisual { Label: "Settings" } ).Bounds.Center;
        daemon.Controller.Handle( new PointerButton( 0, at, MouseButton.Left, true, Modifiers.None ) );
        var result = daemon.Controller.Handle( new PointerButton( 0, at, MouseButton.Left, false, Modifiers.None ) );
        var launch = Assert.Single( result.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "daemon", launch.Section );
        Assert.Equal( "daemon.updateCheckHours", launch.Field?.ToString( ) );
    }
}
