using System.Runtime.Versioning;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Portals;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class TrayLauncherTests : IDisposable
{
    private const string Page = "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0";

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-tray-launcher-" ).FullName;

    [Fact]
    public async Task WithoutAPortalTheHelperGetsTheFileUriOrThePageAsItsOneArgument( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$#\" \"$1\" >> \"$0.args\"\n" );
        var file = Path.Combine( _root, "config # ü.json" );
        File.WriteAllText( file, "{}" );
        var launcher = new TrayLauncher( new PortalFolderOpener( NullLogger.Instance, busAddress: " " ), new( helper.Path ) );

        Assert.Null( await launcher.OpenFileAsync( file, TestContext.Current.CancellationToken ) );
        Assert.Null( await launcher.OpenFolderAsync( _root, TestContext.Current.CancellationToken ) );
        Assert.Null( await launcher.OpenPageAsync( Page, TestContext.Current.CancellationToken ) );

        Assert.Equal( ["1", new Uri( file ).AbsoluteUri, "1", new Uri( _root ).AbsoluteUri, "1", Page], File.ReadAllLines( helper.Path + ".args" ) );
    }

    [Fact( Timeout = 10_000 )]
    public async Task APortalRefusalIsFinalAndAMissingHelperSaysWhy( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.ReplyError( "org.freedesktop.portal.Error.Failed" ) );
        var missing = Path.Combine( _root, "missing-helper" );
        var refused = new TrayLauncher( new PortalFolderOpener( NullLogger.Instance, bus.Address ), new( missing ) );
        var unavailable = new TrayLauncher( new PortalFolderOpener( NullLogger.Instance, busAddress: " " ), new( missing ) );

        Assert.Equal( "Not here.", (await refused.OpenPageAsync( Page, TestContext.Current.CancellationToken ))?.Format( UiText.English ) );
        Assert.Equal( "Start", (await unavailable.OpenPageAsync( Page, TestContext.Current.CancellationToken ))?.Format( UiText.English ) );
    }

    [Fact]
    public async Task AFileThatVanishedBeforeThePortalIsReportedAndNothingIsCreated( )
    {
        var file = Path.Combine( _root, "gone.json" );
        var launcher = new TrayLauncher( new PortalFolderOpener( NullLogger.Instance, busAddress: "unix:path=/nonexistent/sm-tray-launcher-bus" ),
            new( Path.Combine( _root, "missing-helper" ) ) );

        Assert.NotNull( await launcher.OpenFileAsync( file, TestContext.Current.CancellationToken ) );
        Assert.False( File.Exists( file ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
