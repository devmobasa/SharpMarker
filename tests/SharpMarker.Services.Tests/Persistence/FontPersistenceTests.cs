using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class FontPersistenceTests
{
    [Fact]
    public void FontEditsAndTheirHistoryRoundTripWithoutChangingTheSessionSchemaOrUnknownStoredNames( )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { FontFamily = "Missing portable face" } } );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "portable" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        s.App.ConfigureFonts( new( [] ) );
        Assert.Contains( "unavailable", s.App.State.Notices.Text, StringComparison.Ordinal );
        var before = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        s.Command( CommandNames.SetFontFamily, "Serif" );
        var after = Assert.Single( s.Scene.Shapes );
        var bytes = SessionCodec.Encode( s.Session, 1, "Fonts.assets", DateTimeOffset.UnixEpoch );
        var restored = SessionCodec.Decode( bytes );
        Assert.True( restored.Success );
        var reopened = Scenario.Start( session: restored.Value!.Session );
        Assert.Equal( "Serif", reopened.Session.Tools.Text.Family );
        Assert.Equal( after, Assert.Single( reopened.Scene.Shapes ) );
        reopened.Command( CommandNames.Undo );
        Assert.Equal( before, Assert.Single( reopened.Scene.Shapes ) );
        Assert.Equal( "Missing portable face", (( TextShape ) reopened.Scene.Shapes[0]).TextStyle.Family );
        reopened.Command( CommandNames.Redo );
        Assert.Equal( after, Assert.Single( reopened.Scene.Shapes ) );
    }
}
