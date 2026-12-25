using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class SessionStartupRestoreTests
{
    [Fact]
    public void WithoutRestoredToolsStartupUsesTheConfiguredDefaultsAndKeepsTheDrawing( )
    {
        var drawn = Scenario
            .Start( )
            .Press( 600, 500 )
            .Move( 700, 530 )
            .Release( )
            .Session;

        var saved = drawn with { Tools = drawn.Tools with { CurrentTool = Tool.Highlighter }, RecentColors = [new Rgba( 1, 2, 3 )] };
        using var stored = new StoredSession( saved, 1, "Current.assets", DateTimeOffset.UtcNow );
        var restored = new LoadResult( stored, null );
        var config = new AppConfig( );

        Assert.Same( saved, SessionCoordinator.RestoredSession( restored, config ) );
        var defaults = SessionCoordinator.RestoredSession( restored, config with { Session = new( ) { RestoreToolState = false } } )!;
        Assert.Equal( Tool.Pen, defaults.Tools.CurrentTool );
        Assert.Empty( defaults.RecentColors );
        Assert.Same( saved.Document, defaults.Document );
        Assert.Null( SessionCoordinator.RestoredSession( new LoadResult( null, LoadError.NotFound ), config ) );
    }
}
