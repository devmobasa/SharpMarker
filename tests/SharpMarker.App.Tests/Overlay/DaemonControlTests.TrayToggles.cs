using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Tray;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    private static readonly AssetId TrayFrozenPixels = new( new string( 'a', 64 ) );

    [Fact]
    public void TrayTogglesSayWhatChoosingThemDoesNextAndCarryNoCheck( )
    {
        var menu = new TrayMenuModel( );
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;

        var shown = menu.Capture( s.App, shown: true, TrayText.English );
        Assert.Equal( ("Turn on passthrough", ( bool? ) null), Toggle( shown, 2 ) );
        Assert.Equal( ("Freeze", ( bool? ) null), Toggle( shown, 3 ) );

        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( ("Turn off passthrough", ( bool? ) null), Toggle( menu.Capture( s.App, shown: true, TrayText.English ), 2 ) );
        Assert.Equal( "Turn on passthrough", Toggle( menu.Capture( s.App, shown: false, TrayText.English ), 2 ).Label );

        s
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.ToggleFreeze );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( TrayFrozenPixels, true ), new byte[] { 1 } ) );
        Assert.Equal( ("Go live", ( bool? ) null), Toggle( menu.Capture( s.App, shown: true, TrayText.English ), 3 ) );
    }

    [Fact]
    public void TheChineseTrayNamesPassthroughForWhatChoosingItDoesNext( )
    {
        var menu = new TrayMenuModel( );
        var s = Scenario.Start( uiText: UiText.SimplifiedChinese );
        s.App.PassthroughSupported = true;
        var text = new SimplifiedChineseTrayText( );

        Assert.Equal( "开启穿透", Toggle( menu.Capture( s.App, shown: true, text ), 2 ).Label );

        s.Command( CommandNames.TogglePassthrough );

        Assert.Equal( "关闭穿透", Toggle( menu.Capture( s.App, shown: true, text ), 2 ).Label );
    }

    private static (string Label, bool? Checked) Toggle( TraySnapshot snapshot, int id )
    {
        var item = snapshot.Items.Single( item => item.Id == id );

        return (item.Label, item.Checked);
    }
}
