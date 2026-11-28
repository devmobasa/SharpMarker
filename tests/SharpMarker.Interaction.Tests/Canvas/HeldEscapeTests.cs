using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Escape takes one step of the canvas's chain per press: a held Escape's repeats do nothing.</summary>
public sealed class HeldEscapeTests
{
    [Fact]
    public void AHeldEscapeClearsTheSelectionAndGoesNoFurther( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 100, 100 )
            .Move( 200, 150 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.NotEmpty( s.App.State.Selection );
        s.Key( TestKeys.Escape )
            .Key( TestKeys.Escape, repeat: true )
            .Key( TestKeys.Escape, repeat: true );

        Assert.Empty( s.App.State.Selection );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );

        s.Key( TestKeys.Escape, pressed: false )
            .Key( TestKeys.Escape );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }
}
