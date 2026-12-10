using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed class TourNavigationTests
{
    [Fact]
    public void SpaceDragMovesThePracticeBoardAndOnlyATapContinues( )
    {
        var s = Toured( );
        var shapes = s.Scene.Shapes;
        var offset = s.App.State.Viewport.Offset;

        s
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 460, 340 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
        Assert.Equal( shapes, s.Scene.Shapes );
        Assert.NotEqual( offset, s.App.State.Viewport.Offset );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, repeat: true );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );

        s.Key( TestKeys.Space, pressed: false );

        Assert.Equal( "Colour and size", Card( s )!.Title );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ChangingTheCardCancelsAnEarlierSpaceTap( bool goBack )
    {
        var s = Toured( );
        s.Key( TestKeys.Space );
        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );
        Assert.Equal( "Colour and size", Card( s )!.Title );
        if ( goBack )
        {
            Click( s, TourCardLayout.BackBox( Card( s )!.Panel ) );
        }

        var expected = goBack ? "Draw, then undo" : "Colour and size";

        s
            .Key( TestKeys.Space, repeat: true )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( expected, Card( s )!.Title );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( goBack ? "Colour and size" : "Menus where you point", Card( s )!.Title );
    }

    [Fact]
    public void SpaceContinuesAndBackRevisitsACompletedStep( )
    {
        var s = Toured( );
        Draw( s );
        s.Key( TestKeys.CtrlZ );

        Click( s, TourCardLayout.BackBox( Card( s )!.Panel ) );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
        Assert.All( Card( s )!.Tasks, task => Assert.True( task.Done ) );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( "Colour and size", Card( s )!.Title );
        Assert.Contains( "Space", Card( s )!.NextLabel );
    }

    [Fact]
    public void SpaceInThePaletteKeepsTheTourOnItsStep( )
    {
        var s = Toured( );
        s.Key( TestKeys.CtrlK );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, pressed: false )
            .Key( TestKeys.Escape );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
    }

    [Fact]
    public void SkipEndsTheTourEvenOnTheBackgroundStep( )
    {
        var s = BackgroundCard( );

        Click( s, TourCardLayout.SkipBox( Card( s )!.Panel ) );

        Assert.Equal( TourProgress.Skipped, Saved( s ).Tour );
        Assert.False( Saved( s ).BackgroundAnswered );
    }
}
