using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ArrowDefaultsConfigTests
{
    private static readonly AppConfig Config = new( )
    {
        Drawing = new( )
        {
            ArrowHeadLength = 47,
            ArrowHeadAngle = 39,
            ArrowStyle = DefaultArrowStyle.Curved,
            ArrowHeads = DefaultArrowHeads.Both
        }
    };

    [Theory]
    [InlineData( DefaultArrowStyle.Standard, DefaultArrowHeads.End, ArrowStyle.Standard, ArrowHeads.End )]
    [InlineData( DefaultArrowStyle.Pointy, DefaultArrowHeads.Start, ArrowStyle.Pointy, ArrowHeads.Start )]
    [InlineData( DefaultArrowStyle.Curved, DefaultArrowHeads.Both, ArrowStyle.Curved, ArrowHeads.Both )]
    public void ANewSessionDrawsWithItsConfiguredArrowDefaults(
        DefaultArrowStyle style, DefaultArrowHeads heads, ArrowStyle expectedStyle, ArrowHeads expectedHeads )
    {
        var config = Config with { Drawing = Config.Drawing with { ArrowStyle = style, ArrowHeads = heads } };
        var s = Draw( Scenario.Start( config ) );
        var arrow = Assert.IsType<ArrowShape>( Assert.Single( s.Scene.Shapes ) );

        Assert.Equal( 47, arrow.HeadLength );
        Assert.Equal( 39, arrow.HeadAngle );
        Assert.Equal( expectedStyle, arrow.ArrowStyle );
        Assert.Equal( expectedHeads, arrow.Heads );
    }

    [Fact]
    public void ReloadPreservesToolsAndPresetsAndResetUsesTheReloadedDefaultsWithoutChangingAnArrow( )
    {
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { Arrow = new( HeadLength: 480, HeadAngle: 80 ) } };
        var s = Draw( Scenario.Start( session: session ) ).Command( PresetSlotCommands.Save( 1 ) );
        var document = s.Session.Document;
        var histories = s.Session.Histories;
        var tools = s.Session.Tools;
        var slots = s.App.State.StyleLibrary.PresetSlots;

        s.App.ApplyConfiguration( Config );

        Assert.Equal( tools.Arrow, s.Session.Tools.Arrow );
        Assert.Same( document, s.Session.Document );
        Assert.Equal( slots, s.App.State.StyleLibrary.PresetSlots );

        s.Command( CommandNames.ClearSavedToolState );

        Assert.Equal( new ArrowDefaults( ArrowStyle.Curved, ArrowHeads.Both, HeadLength: 47, HeadAngle: 39 ), s.Session.Tools.Arrow );
        Assert.Same( document, s.Session.Document );
        Assert.Same( histories, s.Session.Histories );
        Assert.Equal( slots, s.App.State.StyleLibrary.PresetSlots );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( tools.Arrow, s.Session.Tools.Arrow );
        Assert.Same( document, s.Session.Document );
    }

    [Fact]
    public void RestoredToolsWinOverConfigurationAndSurviveUnrelatedReloads( )
    {
        var original = Draw( Scenario.Start( ) ).Command( CommandNames.ArrowHeadsStart );
        var restored = Scenario.Start( Config, original.Session );
        var tools = restored.Session.Tools;
        var changed = Config with { Drawing = Config.Drawing with { DefaultThickness = 17 } };

        restored.App.ApplyConfiguration( changed );

        Assert.Equal( tools.Arrow, restored.Session.Tools.Arrow );
        Assert.Same( original.Session.Document, restored.Session.Document );
        Draw( restored );
        var arrow = Assert.IsType<ArrowShape>( restored.Scene.Shapes[1] );
        Assert.Equal( ArrowHeads.Start, arrow.Heads );
        Assert.Equal( 32, arrow.HeadLength );
        Assert.Equal( 28, arrow.HeadAngle );
        Assert.Equal( ArrowStyle.Standard, arrow.ArrowStyle );
    }

    private static Scenario Draw( Scenario s ) => s
        .Command( CommandNames.EnterArrowMode )
        .Press( 300, 250 )
        .Move( 500, 250 )
        .Release( );
}
