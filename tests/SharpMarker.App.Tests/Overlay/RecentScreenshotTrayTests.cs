using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class RecentScreenshotTrayTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory( "sm-tray-captures-" );

    [Fact]
    public void TheRecentScreenshotsMenuIsDisabledUntilAFileIsSaved( )
    {
        var controller = Scenario.StartCanvas( ).App;
        var model = new TrayMenuModel( );

        var snapshot = model.Capture( controller, false, TrayText.English );

        var recents = Assert.Single( snapshot.Items, item => item.Label == "Recent screenshots" );
        Assert.False( recents.Enabled );
        Assert.Empty( recents.Children );
    }

    [Theory]
    [InlineData( false, "Recent screenshots", "Copy", "Show in folder" )]
    [InlineData( true, "最近的截图", "复制", "在文件夹中显示" )]
    public void RecentScreenshotsOfferExactlyFiveFilesWithStableActions( bool chinese, string group, string copy, string reveal )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var controller = Scenario.StartCanvas( uiText: text ).App;
        var model = new TrayMenuModel( );
        var now = DateTimeOffset.UnixEpoch;
        var recent = Enumerable
            .Range( 1, 6 )
            .Select( index => new RecentCapture( now.AddMinutes( -index ), $"/tmp/capture-{index}.png", false ) )
            .ToImmutableArray( );

        var first = model.Capture( controller, true, TrayText.English, recent: recent );
        var items = Assert.Single( first.Items, item => item.Label == group ).Children;
        var newer = new RecentCapture( now, "/tmp/new.png", true );
        var second = model.Capture( controller, true, TrayText.English, recent: recent.Insert( 0, newer ) );
        var refreshed = Assert.Single( second.Items, item => item.Label == group ).Children;

        Assert.Equal( 5, items.Length );
        Assert.StartsWith( "capture-1.png · ", items[0].Label, StringComparison.Ordinal );
        Assert.Equal( chinese, items[0].Label.Contains( '/' ) );
        Assert.Equal( [copy, reveal], items[0].Children.Select( action => action.Label ) );
        Assert.Equal( ["copy_recent_screenshot", "reveal_recent_screenshot"], items[0].Children.Select( action => action.Action!.Command ) );
        Assert.All( items[0].Children, action => Assert.Equal( recent[0].Path, action.Action!.Value ) );
        Assert.Equal( items[0].Children[0].Id, refreshed[1].Children[0].Id );
    }

    [Fact]
    public void RefreshReplacesDeletedRowsWithTheNextExistingScreenshot( )
    {
        var history = new CaptureRecents( AppPaths.ForProfile( _folder.FullName ) );
        var model = new TrayMenuModel( );
        var controller = Scenario.StartCanvas( ).App;
        for ( var index = 0; index < 6; index++ )
        {
            var path = Path.Combine( _folder.FullName, $"capture-{index}.png" );
            File.WriteAllBytes( path, [1] );
            history.Record( new( DateTimeOffset.UnixEpoch.AddMinutes( index ), path, false ) );
        }

        model.ReplaceRecentScreenshots( history.Read( ) );
        for ( var index = 1; index < 6; index++ )
        {
            File.Delete( Path.Combine( _folder.FullName, $"capture-{index}.png" ) );
        }

        model.ReplaceRecentScreenshots( history.Read( ) );
        var snapshot = model.Capture( controller, false, TrayText.English, recent: model.RecentScreenshots );

        var recents = Assert.Single( snapshot.Items, item => item.Label == "Recent screenshots" );
        Assert.StartsWith( "capture-0.png · ", Assert.Single( recents.Children ).Label, StringComparison.Ordinal );
    }

    public void Dispose( ) => _folder.Delete( recursive: true );
}
