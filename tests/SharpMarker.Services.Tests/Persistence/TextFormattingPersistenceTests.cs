using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class TextFormattingPersistenceTests
{
    [Fact]
    public void FormattingAndItsUndoHistorySurviveSaveAndLoad( )
    {
        var config = new AppConfig { Drawing = new( ) { FontWeight = 400, FontItalic = false, TextHalo = false } };
        var s = Scenario.StartCanvas( config ).Command( CommandNames.EnterTextMode ).Press( 300, 300 ).Release( );
        s.Text( "portable text" ).Key( TestKeys.Enter ).Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var before = Assert.Single( s.Scene.Shapes );
        s.Command( CommandNames.SetTextWeight, 600 ).Command( CommandNames.ToggleTextItalic ).Command( CommandNames.ToggleTextHalo );
        var after = Assert.Single( s.Scene.Shapes );
        var bytes = SessionCodec.Encode( s.Session, 1, "Text.assets", DateTimeOffset.UnixEpoch );
        var decoded = SessionCodec.Decode( bytes );
        Assert.True( decoded.Success );
        var reopened = Scenario.StartCanvas( config, session: decoded.Value!.Session );

        Assert.Equal( after, Assert.Single( reopened.Scene.Shapes ) );
        var style = Assert.IsType<TextShape>( Assert.Single( reopened.Scene.Shapes ) ).TextStyle;
        Assert.Equal( 600, style.Weight );
        Assert.True( style.Italic );
        Assert.True( style.Halo );
        Assert.Equal( style, reopened.Session.Tools.Text );
        reopened.Command( CommandNames.Undo ).Command( CommandNames.Undo ).Command( CommandNames.Undo );
        Assert.Equal( before, Assert.Single( reopened.Scene.Shapes ) );
        reopened.Command( CommandNames.Redo ).Command( CommandNames.Redo ).Command( CommandNames.Redo );
        Assert.Equal( after, Assert.Single( reopened.Scene.Shapes ) );
    }
}
