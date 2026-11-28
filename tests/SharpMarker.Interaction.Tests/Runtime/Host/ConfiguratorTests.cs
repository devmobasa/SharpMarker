using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ConfiguratorTests
{
    [Fact]
    public void F11CommitsTextAndOwnsAModalCancelableOperation( )
    {
        var scene = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 220, 220 )
            .Release( )
            .Text( "keep me" );

        scene.Key( TestKeys.F11 );
        Assert.Equal( "keep me", Assert.IsType<TextShape>( Assert.Single( scene.Scene.Shapes ) )
            .Text );

        Assert.True( scene.App.State.Operations.IsBusy( OperationSlot.Configurator ) );
        Assert.Contains( "configurator", scene.Surfaces );
        scene.Key( TestKeys.Delete );
        Assert.Single( scene.Scene.Shapes );
        scene.Key( TestKeys.Escape );
        var canceled = Assert.Single( scene.Effects.OfType<CancelOperation>( ) );
        Assert.True( scene.App.State.Operations.IsBusy( OperationSlot.Configurator ) );
        scene.Send( new Completed( 0, canceled.Operation, OperationCompletion.Of( new OperationMessage( "Canceled" ) ) ) );
        Assert.False( scene.App.State.Operations.IsBusy( OperationSlot.Configurator ) );
        Assert.DoesNotContain( "configurator", scene.Surfaces );
    }
}
