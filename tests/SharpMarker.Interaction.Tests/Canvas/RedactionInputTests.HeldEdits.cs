using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A blur that waited for its pixels can arrive while another edit is held. That edit was built on the page before the blur, and its
/// release would commit that page back over it, so it ends as the blur arrives and its release does nothing.
/// </summary>
public sealed partial class RedactionInputTests
{
    [Fact]
    public void AStrokeHeldWhileABlurArrivesEndsAndKeepsTheBlur( )
    {
        var s = BlurPending( )
            .Command( CommandNames.EnterPenMode )
            .Press( 230, 400 )
            .Move( 320, 420 );

        FinishFreeze( s );
        s
            .Move( 340, 440 )
            .Release( );

        var redaction = Assert.Single( s.Scene.Shapes );
        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( redaction ).Mode );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void AMoveHeldWhileABlurArrivesEndsAndKeepsTheBlurAndTheShapeInPlace( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 500, 400 )
            .Move( 600, 480 )
            .Release( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var rectangle = Assert.Single( s.Scene.Shapes );
        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 550, 400 )
            .Move( 700, 600 );

        FinishFreeze( s );
        s
            .Move( 720, 620 )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( rectangle, s.Scene.Shapes[0] );
        Assert.IsType<RedactionShape>( s.Scene.Shapes[1] );
    }

    [Fact]
    public void AStrokeHeldWhenABlurFallsBackToSecureEndsAndKeepsTheRedaction( )
    {
        var s = BlurPending( )
            .Command( CommandNames.EnterPenMode )
            .Press( 230, 400 )
            .Move( 320, 420 )
            .Advance( 4_100 )
            .Move( 340, 440 )
            .Release( );

        var redaction = Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.NotEqual( RedactionMode.Blur, redaction.Mode );
    }

    [Fact]
    public void AStylePreviewOfTheSelectionOpenWhileABlurArrivesEndsAndKeepsTheBlur( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 500, 400 )
            .Move( 600, 480 )
            .Release( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var rectangle = Assert.Single( s.Scene.Shapes );
        var edit = s.App.BeginStyleEdit( )!;
        Assert.True( edit.Preview( SharpMarker.Domain.DrawingPropertyNames.Width, new PropertyValue.Number( 12 ) ) );

        FinishFreeze( s );
        s.Effects.AddRange( edit.Commit( )
            .Effects );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( rectangle, s.Scene.Shapes[0] );
        Assert.IsType<RedactionShape>( s.Scene.Shapes[1] );
    }

    [Fact]
    public void AStrokeStartedAfterABlurArrivesIsKeptWithIt( )
    {
        var s = BlurPending( );
        FinishFreeze( s );
        s
            .Command( CommandNames.EnterPenMode )
            .Press( 230, 400 )
            .Move( 320, 420 )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.IsType<RedactionShape>( s.Scene.Shapes[0] );
        Assert.Equal( 2, s.UndoCount );
    }

    private static Scenario BlurPending( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterRedactionMode )
        .Command( CommandNames.RedactionBlur )
        .Press( 200, 200 )
        .Move( 300, 260 )
        .Release( );
}
