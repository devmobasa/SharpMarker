using SharpMarker.Proofs.Spikes;

namespace SharpMarker.Proofs.Tests;

public sealed class InputFixtureTests
{
    [Theory]
    [InlineData( "keyboard" )]
    [InlineData( "lock" )]
    public void FixturesRejectRelativeSocketsBeforeConnecting( string fixture )
    {
        var error = Assert.Throws<ProofFailure>( ( ) =>
        {
            if ( fixture == "keyboard" )
            {
                HoldKeyboard.Run( "wayland-0" );
            }
            else
            {
                SessionLock.Run( "wayland-0" );
            }
        } );

        Assert.Equal( "The fixture requires an owned private compositor socket.", error.Message );
    }
}
