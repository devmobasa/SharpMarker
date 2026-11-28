using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class MessageSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-message-config" ).FullName;

    [Fact]
    public void MessageDefaultsArePartOfTheWrittenConfiguration( )
    {
        var overlay = JsonNode.Parse( ConfigurationStore.Format( new( ) ) )!["overlay"]!;

        Assert.Equal( 6000, overlay["noticeMs"]!.GetValue<int>( ) );
        Assert.Equal( 8000, overlay["toastMs"]!.GetValue<int>( ) );
        Assert.True( overlay["toastPauseOnHover"]!.GetValue<bool>( ) );
        Assert.Equal( "bottomLeft", overlay["decisionPosition"]!.GetValue<string>( ) );
        Assert.Equal( "untilRestart", overlay["decisionLater"]!.GetValue<string>( ) );
    }

    [Theory]
    [InlineData( -1, -1, 2000, 3000 )]
    [InlineData( 999999, 999999, 30000, 60000 )]
    [InlineData( 6000, 8000, 6000, 8000 )]
    public void LifetimesClampAndEveryMessageSettingRoundTrips( int notice, int toast, int expectedNotice, int expectedToast )
    {
        var paths = AppPaths.ForProfile( _root );
        var store = new ConfigurationStore( paths );
        var config = new AppConfig
        {
            Overlay = new( )
            {
                NoticeMs = notice,
                ToastMs = toast,
                ToastPauseOnHover = false,
                DecisionPosition = DecisionPosition.TopCenter,
                DecisionLater = DecisionLater.UntilChanged
            }
        };

        Assert.True( store.Save( config ).Success );
        var loaded = store.Load( );

        Assert.Empty( loaded.Issues );
        Assert.Equal( expectedNotice, loaded.Config.Overlay.NoticeMs );
        Assert.Equal( expectedToast, loaded.Config.Overlay.ToastMs );
        Assert.False( loaded.Config.Overlay.ToastPauseOnHover );
        Assert.Equal( DecisionPosition.TopCenter, loaded.Config.Overlay.DecisionPosition );
        Assert.Equal( DecisionLater.UntilChanged, loaded.Config.Overlay.DecisionLater );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
