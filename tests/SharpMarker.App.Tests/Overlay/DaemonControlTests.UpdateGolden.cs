using System.Net;
using System.Text;
using SharpMarker.Services.Updates;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>A release-available completion and its unchanged tray, captured from unmodified main.</summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public async Task ReleaseAvailableEnglishRemainsUnchanged( )
    {
        using var http = new HttpClient( new GoldenReleaseFeed( ) );
        var result = await new ReleaseFeedClient( http ).RunAsync( "https://example.test/releases", "1.0.0", false,
            TestContext.Current.CancellationToken );
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new UpdateChecked( result, true ) );
        var rows = new StringBuilder( );
        rows.AppendLine( "Release available | " + daemon.Controller.State.Notices.Text );
        var tray = new TrayMenuModel( ).Capture( daemon.Controller, true, TrayText.English );
        rows.AppendLine( "Tray after release available | " + tray.Description );
        foreach ( var item in tray.Items.Where( item => !item.Separator ) )
        {
            rows.AppendLine( $"{item.Id} | {item.Label} | {item.Enabled} | {item.Checked}".TrimEnd( ) );
        }

        ServiceEnglishGoldenTests.Verify( rows.ToString( ) );
    }

    private sealed class GoldenReleaseFeed : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken ) =>
            Task.FromResult( new HttpResponseMessage( HttpStatusCode.OK )
            {
                Content = new StringContent( """{"tag_name":"v2.0.0","html_url":"https://example.test/notes"}""" )
            } );
    }
}
