using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Callouts number themselves; as Wayscriber's "Reset numbering to 1", Restart at 1 makes the next one 1 again.</summary>
public sealed class CalloutNumberingTests
{
    [Fact]
    public void RestartAt1OnTheCalloutRowNumbersTheNextCallout1AndUndoBringsTheCountBack( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterCalloutMode );

        Assert.False( Restart( s )
            .Enabled );

        s
            .Press( 300, 300 )
            .Release( )
            .Press( 400, 300 )
            .Release( )
            .Press( 500, 300 )
            .Release( );

        Assert.True( Restart( s )
            .Enabled );

        Hover( s );
        Assert.Contains( s.App.Build( ),
            node => node.Key.Owner == "toolbar:tooltip" && node.Payload is WidgetVisual { Label: "Number the next callout 1 instead of 4" } );

        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:callout-restart-numbers" ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( )
            .Press( 600, 300 )
            .Release( );

        Assert.Equal( [1, 2, 3, 1], s
            .Scene.Shapes.OfType<CalloutShape>( )
            .Select( callout => callout.Number ) );

        s
            .Command( CommandNames.Undo )
            .Command( CommandNames.Undo );

        Assert.Equal( 4, s.Scene.NextCallout );
    }

    [Fact]
    public void TheMenuAndPaletteOfferIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterCalloutMode )
            .Press( 300, 300 )
            .Release( )
            .Command( CommandNames.RestartCalloutNumbers );

        Assert.Equal( 1, s.Scene.NextCallout );
        Assert.Contains( "Restart callout numbers", s.App.Commands.Get( CommandNames.RestartCalloutNumbers )
            .Label );
    }

    private static WidgetVisual Restart( Scenario s ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:callout-restart-numbers" )
            .Payload );

    private static void Hover( Scenario s )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:callout-restart-numbers" ).Bounds.Center;

        s
            .Move( center.X, center.Y )
            .Advance( 300 );
    }
}
