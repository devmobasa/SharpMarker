using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenRecordingTests
{
    /// <summary>Record screen again while its offer to start is open keeps the one offer, which still starts and closes as usual.</summary>
    [Fact]
    public void RecordScreenAgainWhileOfferedKeepsTheOneOffer( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );

        s.Command( CommandNames.RecordScreen );

        Assert.Equal( RecordingPhase.Ready, s.App.State.Recording );
        Assert.Single( s.App.Build( ), node => node.Payload is WidgetVisual { Label: Warning } );

        s.Key( "Escape" );

        Assert.Null( Label( s, Warning ) );
        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );

        s.Command( CommandNames.RecordScreen ).Command( CommandNames.RecordScreen );
        Click( s, "Start" );

        Assert.Single( s.Effects.OfType<StartScreenRecording>( ) );
        Assert.Equal( RecordingPhase.Starting, s.App.State.Recording );
    }

    /// <summary>
    /// The offer lasts as long as its card. Hiding the overlay or opening another page closes the card without its Cancel, which must not
    /// leave the recording offered with nothing to start it from.
    /// </summary>
    [Theory]
    [InlineData( Hide )]
    [InlineData( CommandNames.NewScene )]
    public void TheOfferEndsWithItsCard( string closer )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );

        if ( closer == Hide )
        {
            s.App.Suspend( );
        }
        else
        {
            s.Command( closer );
        }

        Assert.Null( Label( s, Warning ) );
        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
    }

    private const string Hide = "hide";
}
