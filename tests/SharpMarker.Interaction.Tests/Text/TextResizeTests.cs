using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Side grips set how wide text wraps; corners scale the text and its wrap together.</summary>
public sealed class TextResizeTests
{
    [Theory]
    [InlineData( "e", 80, 200f, 200f, 200f )]
    [InlineData( "e", -40, 80f, 200f, 200f )]
    [InlineData( "e", -100, 40f, 200f, 200f )]
    [InlineData( "w", -80, 200f, 320f, 200f )]
    public void SideGripsChangeTheWrapWidthAndKeepTheFontSize( string grip, float dx, float wrap, float fixedX, float top )
    {
        var s = Scenario
            .Start( session: TextSession( 120 ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Drag( s, grip, dx, 0 );

        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( wrap, text.WrapWidth!.Value, 3 );
        Assert.Equal( 20, text.TextStyle.Size );
        var bounds = s.App.State.Kinds.WorldBounds( text, s.App.State.ShapeContext );
        Assert.Equal( fixedX, grip == "e" ? bounds.Left : bounds.Right, 3 );
        Assert.Equal( top, bounds.Top, 3 );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void ASideGripStartsWrappingTextThatDidNotWrap( )
    {
        var s = Scenario
            .Start( session: TextSession( null ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Drag( s, "e", 80, 0 );

        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 200, text.WrapWidth!.Value, 3 );
        Assert.Equal( 20, text.TextStyle.Size );
    }

    [Fact]
    public void ACornerScalesTheFontAndTheWrapWidthTogether( )
    {
        var s = Scenario
            .Start( session: TextSession( 120 ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Drag( s, "se", 60, 0 );

        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 30, text.TextStyle.Size, 3 );
        Assert.Equal( 180, text.WrapWidth!.Value, 3 );
    }

    private static void Drag( Scenario s, string grip, float dx, float dy )
    {
        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:" + grip ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + dx, handle.Y + dy )
            .Release( );
    }

    /// <summary>Twelve characters of 20 px text: 120 px wide in the fixed test metrics, at (200, 200).</summary>
    private static Session TextSession( float? wrap )
    {
        var session = Session.Create( );
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Text ),
            Text = "Agenda notes",
            TextStyle = session.Tools.Text,
            WrapWidth = wrap
        };

        return session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [text] }] } };
    }
}
