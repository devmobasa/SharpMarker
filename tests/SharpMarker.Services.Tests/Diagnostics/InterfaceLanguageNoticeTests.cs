using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Images;
using SharpMarker.Services.Shortcuts;
using SharpMarker.Services.Updates;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class InterfaceLanguageNoticeTests
{
    [Theory]
    [InlineData( "file", false )]
    [InlineData( "clipboard", false )]
    [InlineData( "clipboard", true )]
    [InlineData( "both", false )]
    [InlineData( "both", true )]
    [Trait( "Category", "Linux" )]
    public async Task DeliveryOutcomesReachTheOverlayInItsCompletionLanguage( string sink, bool fails )
    {
        var root = Directory.CreateTempSubdirectory( "sm-localized-delivery-" );
        try
        {
            using var copy = new StandInTool( fails ? "cat >/dev/null\nexit 2\n" : "cat >/dev/null\n" );
            var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System, writer: copy.Path ) );
            var result = await delivery.DeliverAsync( [1], sink,
                new( ) { ScreenshotDirectory = root.FullName, FilenameTemplate = "sample", CopyToClipboard = false },
                new( "Saved name" ), TestContext.Current.CancellationToken );
            var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
            var request = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
            s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
            if ( result.Success )
            {
                s.Complete( request, new OperationMessage( result.Feedback, savedPath: result.SavedPath ) );
            }
            else
            {
                s.Complete( request, new OperationFailure( result.Feedback ) );
            }

            var shown = s.App.State.Notices.Text ?? "";
            if ( result is { Success: true, SavedPath: not null } )
            {
                var labels = s.App.Build( ).Where( node => node.Key.Owner.StartsWith( "saved", StringComparison.Ordinal ) )
                    .Select( node => node.Payload ).OfType<WidgetVisual>( ).Select( widget => widget.Label ).Where( label => label.Length > 0 ).ToArray( );
                Assert.NotEmpty( labels );
                Assert.All( labels, label => Assert.StartsWith( "[!!", label, StringComparison.Ordinal ) );
                shown = string.Join( '\n', labels );
            }

            Assert.Contains( "[!!", shown, StringComparison.Ordinal );
            Assert.DoesNotContain( "Saved ", shown, StringComparison.Ordinal );
            Assert.DoesNotContain( "Copied screenshot", shown, StringComparison.Ordinal );
            Assert.DoesNotContain( "Clipboard copy failed", shown, StringComparison.Ordinal );
            if ( result.SavedPath is not null )
            {
                Assert.Contains( "sample.png", shown, StringComparison.Ordinal );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task CaptureAndImportRefusalsKeepTheirIdentityUntilTheOwnerReceivesThem( )
    {
        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System ) );
        var result = await delivery.RunAsync( new( "TEST", 0, 0, 1, 1, 1, 1 ), "full", "clipboard",
            new( ) { AllowPortalFallback = false }, new( "Saved name" ), TestContext.Current.CancellationToken );
        var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        s.Complete( Assert.Single( s.Effects.OfType<ExportCanvas>( ) ), new OperationFailure( result.Feedback ) );
        Assert.Equal( PseudoLocale.Expand( "Direct capture is unavailable" ), s.App.State.Notices.Text );
        var image = ImageImporter.Admit( [1], TestContext.Current.CancellationToken );
        s = Scenario.Start( ).Command( CommandNames.ImportImageScene );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        s.Complete( Assert.Single( s.Effects.OfType<OpenFileDialog>( ) ), new OperationFailure( image.Failure! ) );
        Assert.Equal( PseudoLocale.Expand( "Image not added: the PNG file is incomplete" ), s.App.State.Notices.Text );
    }

    [Fact]
    public async Task FileChooserTitlesAndFiltersUseTheCapturedLanguageAndKeepFilePatterns( )
    {
        using var bus = PrivateBus.Start( );
        var uri = new Uri( Path.Combine( Path.GetTempPath( ), "selected image.png" ) ).AbsoluteUri;
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondBeforeReply, 0, uri ) );
        var text = new EnglishServiceText( PseudoLocale.Expand ).FileChoosers;
        var chooser = new PortalFileChooser( NullLogger.Instance, text, bus.Address );
        await chooser.OpenPngAsync( text.ChooseImage, TestContext.Current.CancellationToken );
        var call = await portal.Call;
        Assert.Equal( PseudoLocale.Expand( "Choose image" ), call.Title );
        Assert.StartsWith( PseudoLocale.Expand( "PNG and JPEG images" ) + ":0:*.png,0:*.jpg,0:*.jpeg", Assert.Single( call.Filters ),
            StringComparison.Ordinal );
    }

    [Fact]
    public async Task ReleaseFeedbackTransformsItsMessageAndKeepsVersionsAndLinksVerbatim( )
    {
        using var http = new HttpClient( new Feed( ) );
        var result = await new ReleaseFeedClient( http ).RunAsync( "https://example.test/releases", "1.0.0", false,
            TestContext.Current.CancellationToken );
        Assert.False( result.Failed );
        var message = result.Feedback.Format( PseudoLocale.Text );
        Assert.StartsWith( "[!! Wåyscribër", message, StringComparison.Ordinal );
        Assert.Contains( "2.0.0", message, StringComparison.Ordinal );
        Assert.Contains( "1.0.0", message, StringComparison.Ordinal );
        Assert.Contains( "https://example.test/notes", message, StringComparison.Ordinal );
        Assert.DoesNotContain( "is available", message, StringComparison.Ordinal );
    }

    private sealed class Feed : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken ) =>
            Task.FromResult( new HttpResponseMessage( HttpStatusCode.OK )
            {
                Content = new StringContent( """{"tag_name":"v2.0.0","html_url":"https://example.test/notes"}""" )
            } );
    }
}
