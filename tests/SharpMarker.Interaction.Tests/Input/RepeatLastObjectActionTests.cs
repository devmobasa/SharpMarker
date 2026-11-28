using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class RepeatLastObjectActionTests
{
    [Fact]
    public void RepeatingARedactionModeEditFromPropertiesAppliesItAgainAsOneStep( )
    {
        var s = RedactionWithProperties( );
        Click( s, "properties:redactionMode:Black out" );
        Assert.Equal( RedactionMode.BlackOut, Mode( s ) );

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.Undo );

        Assert.Equal( RedactionMode.Secure, Mode( s ) );
        var undo = s.UndoCount;

        s.Command( CommandNames.RepeatLastObjectAction );
        Assert.Equal( RedactionMode.BlackOut, Mode( s ) );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void RepeatingAStrengthEditAppliesTheSameStrengthToAnotherRedaction( )
    {
        var s = RedactionWithProperties( )
            .Key( TestKeys.Escape );

        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "strength", new PropertyValue.Number( 30 ) );
        edit.Commit( );
        Assert.Equal( 30, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) )
            .Strength );

        s
            .Command( CommandNames.EnterRedactionMode )
            .Press( 420, 320 )
            .Move( 520, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 470, 360 )
            .Release( )
            .Command( CommandNames.RepeatLastObjectAction );

        Assert.All( s.Scene.Shapes, shape => Assert.Equal( 30, Assert.IsType<RedactionShape>( shape )
            .Strength ) );
    }

    [Fact]
    public void APropertyEditThatDoesNotApplyToTheNewSelectionIsRefusedVisibly( )
    {
        var s = RedactionWithProperties( );
        Click( s, "properties:redactionMode:Black out" );
        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 420, 320 )
            .Move( 520, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 520, 360 )
            .Release( );

        var scene = s.Scene;
        var undo = s.UndoCount;

        s.Command( CommandNames.RepeatLastObjectAction );
        Assert.Same( scene, s.Scene );
        Assert.Equal( undo, s.UndoCount );
        Assert.Equal( "The last property edit does not apply to this selection.", s.App.State.Notices.Text );
    }

    private static Scenario RedactionWithProperties( ) => Scenario
        .Start( )
        .Command( CommandNames.ToggleWhiteboard )
        .Command( CommandNames.EnterRedactionMode )
        .Press( 200, 200 )
        .Move( 320, 280 )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects )
        .Move( 420, 60 )
        .Command( CommandNames.OpenSelectionProperties );

    private static RedactionMode Mode( Scenario s ) => Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) ).Mode;

    private static void Click( Scenario s, string owner )
    {
        var node = s
            .App.Build( )
            .Single( item => item.Key.Owner == owner );

        s
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }
}
