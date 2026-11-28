using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    [Theory]
    [InlineData( "--clear-tool-state" )]
    [InlineData( "--clear-session" )]
    public async Task OfflineMutationsKeepAllShapesAndHistoryWhenThePageExceedsTheConfiguredLimit( string command )
    {
        var drawing = Scenario.StartCanvas( );
        drawing.Command( CommandNames.EnterRectangleMode );

        for ( var index = 0; index < 4; index++ )
        {
            drawing
                .Press( 100 + index * 100, 200 )
                .Move( 140 + index * 100, 240 )
                .Release( );
        }

        drawing.Key( "Ctrl+Z" );
        var session = drawing.Session;
        Assert.Equal( 3, session.Document.Active.Shapes.Length );
        Assert.Equal( 3, session.Histories[session.Document.ActiveScene].Undo.Length );
        Assert.Single( session.Histories[session.Document.ActiveScene].Redo );

        var path = Path.Combine( Profile( "HOME" ), "overfull.wayscriber" );
        SaveSession( path, session );
        WriteConfig( _paths.Config, """{"schemaVersion":1,"session":{"maxShapesPerPage":1}}""" );

        var result = await Run( command, "--session", path );

        Assert.True( result.ExitCode == 0, result.Error );
        var written = path;
        if ( command == "--clear-session" )
        {
            written = Assert.Single( Directory.GetFiles( Profile( "HOME" ), "*.recovery-*.wayscriber" ) );
        }

        using var store = new SessionStore( written );
        using var loaded = store.Load( ).Value;
        Assert.NotNull( loaded );
        Assert.Equal( session.Document.Active.Shapes, loaded.Session.Document.Active.Shapes );

        var history = loaded.Session.Histories[session.Document.ActiveScene];
        Assert.Equal( 3, history.Undo.Length );
        Assert.Single( history.Redo );

        using var expected = JsonDocument.Parse( SessionCodec.Encode( session, 1, loaded.AssetsDir, loaded.SavedAtUtc ) );
        using var actual = JsonDocument.Parse( SessionCodec.Encode( loaded.Session, 1, loaded.AssetsDir, loaded.SavedAtUtc ) );
        Assert.True( JsonElement.DeepEquals( expected.RootElement.GetProperty( "history" ), actual.RootElement.GetProperty( "history" ) ) );

        var undone = HistoryEdits.Undo( loaded.Session, session.Document.ActiveScene, KindCatalog.Create( ) );
        Assert.True( undone.Success );
        Assert.Equal( 2, undone.Value.Document.Active.Shapes.Length );

        var redone = HistoryEdits.Redo( loaded.Session, session.Document.ActiveScene, KindCatalog.Create( ) );
        Assert.True( redone.Success );
        Assert.Equal( 4, redone.Value.Document.Active.Shapes.Length );

        if ( command == "--clear-session" )
        {
            Assert.False( File.Exists( path ) );
            Assert.False( File.Exists( path + ".bak" ) );
        }
    }
}
