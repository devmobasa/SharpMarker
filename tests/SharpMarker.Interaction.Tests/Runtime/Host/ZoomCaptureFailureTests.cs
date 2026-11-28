using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ZoomCaptureFailureTests
{
    [Theory]
    [InlineData( "refused", false )]
    [InlineData( "cancelled", false )]
    [InlineData( "timeout", false )]
    [InlineData( "success", false )]
    [InlineData( "refused", true )]
    [InlineData( "success", true )]
    public void CaptureOutcomeKeepsOnlyASuccessfulZoom( string result, bool wheel )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        var before = s.App.State.Viewport;
        if ( wheel )
        {
            s.Scroll( 1, Modifiers.Ctrl | Modifiers.Alt );
        }
        else
        {
            s.Command( CommandNames.ZoomIn );
        }

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var zoomed = s.App.State.Viewport;
        Assert.True( zoomed.Zoom > before.Zoom );

        switch ( result )
        {
            case "refused":
                s.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "Screenshot refused" ) );

                break;
            case "cancelled":
                s.Complete( capture, OperationCompletion<FrozenCaptured>.Noted( "Screenshot cancelled" ) );

                break;
            case "timeout":
                s.Advance( 4_001 );

                break;
            default:
                s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new AssetId( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

                break;
        }

        var expected = result == "success" ? zoomed : before;
        Assert.Equal( expected.Zoom, s.App.State.Viewport.Zoom );
        Assert.Equal( expected.Pan, s.App.State.Viewport.Pan );
        if ( result != "success" )
        {
            Assert.Null( s.App.State.Viewport.Frozen );
            Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "120%" or "110%" } );
        }
        else
        {
            Assert.NotNull( s.App.State.Viewport.Frozen );
        }
    }
}
