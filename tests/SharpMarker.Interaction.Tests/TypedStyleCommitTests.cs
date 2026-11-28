using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TypedStyleCommitTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ACommittedTextColorSurvivesCommittingOrCancellingTheNextSizeEdit( bool cancelSize )
    {
        var scenario = Scenario.Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 400 )
            .Release( )
            .Text( "Keep both styles" );

        var defaults = scenario.Session.Tools;
        var color = scenario.App.BeginStyleEdit( )!;
        Assert.True( color.Preview( "stroke", new PropertyValue.Color( new( 12, 34, 56 ) ) ) );
        color.Commit( );
        var size = scenario.App.BeginStyleEdit( )!;
        Assert.True( size.Preview( "fontSize", new PropertyValue.Number( 48 ) ) );
        if ( cancelSize )
        {
            size.Cancel( );
        }
        else
        {
            size.Commit( );
        }

        scenario.Key( "Enter" );
        var text = Assert.IsType<TextShape>( Assert.Single( scenario.Scene.Shapes ) );
        Assert.Equal( new Rgba( 12, 34, 56 ), text.Style.Stroke );
        Assert.Equal( cancelSize ? defaults.Text.Size : 48, text.TextStyle.Size );
        Assert.Equal( defaults.Text, scenario.Session.Tools.Text );
        Assert.Equal( defaults.StyleFor( Tool.Text ), scenario.Session.Tools.StyleFor( Tool.Text ) );
    }
}
