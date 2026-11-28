using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class InterfaceLanguageWorkerTests
{
    [Theory]
    [InlineData( FontCatalogIssueKind.NoFonts )]
    [InlineData( FontCatalogIssueKind.Unavailable )]
    public void FontRecoveryUsesTheCompletionLanguageAndLeavesExternalDetailsVerbatim( FontCatalogIssueKind kind )
    {
        var s = Scenario.Start( );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        var issue = new FontCatalogIssue( kind, "external error 语言" );
        s.App.ConfigureFonts( new( [], issue: issue ) );
        Assert.Equal( issue.Format( PseudoLocale.Text.Configuration ), s.App.State.Notices.Text );
        Assert.StartsWith( "[!!", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.DoesNotContain( "using generic font", s.App.State.Notices.Text, StringComparison.Ordinal );
        if ( kind == FontCatalogIssueKind.Unavailable )
        {
            Assert.Contains( "external error 语言", s.App.State.Notices.Text, StringComparison.Ordinal );
        }
    }

    [Theory]
    [InlineData( WorkerNoticeId.KeyboardEmergencyKeys )]
    [InlineData( WorkerNoticeId.KeyboardFallback )]
    [InlineData( WorkerNoticeId.KeyboardPreviousLayout )]
    public void NativeInputRecoveryUsesTheLanguageAtDispatch( WorkerNoticeId kind )
    {
        var s = Scenario.Start( );
        var notice = new InputNotice( 0, kind );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        s.Send( notice );
        Assert.Equal( PseudoLocale.Expand( notice.Feedback.Format( UiText.English ) ), s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AWorkerCompletingAfterTheLanguageChangeUsesTheCurrentLanguage( bool fail )
    {
        var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
        var request = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var posted = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var workers = new OperationWorkers( result =>
        {
            using ( result )
            {
                posted.SetResult( (( ServiceCompleted ) result).Take( ) );
            }
        }, NullLogger.Instance );

        workers.Start<OperationMessage>( request.Operation, async stop =>
        {
            await release.Task.WaitAsync( stop );
            if ( fail )
            {
                throw new IOException( "Worker failed after language change" );
            }

            return new OperationMessage( WorkerNoticeId.CaptureFolderOpened );
        } );

        s.App.Tell( "Existing notice" );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Equal( "Existing notice", s.App.State.Notices.Text );
        release.SetResult( );
        using var completion = await posted.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        s.Complete( request.Operation, completion );
        var expected = fail ? "Operation failed; the drawing was retained" : "Capture folder opened";
        Assert.Equal( PseudoLocale.Expand( expected ), s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( SettingsError.InvalidJson, "not valid JSON" )]
    [InlineData( SettingsError.InvalidValue, "value not allowed" )]
    [InlineData( SettingsError.TooLarge, "file is too large" )]
    public void ConfigurationIssuesUseSelectedTextAndKeepTheirStructuredIdentity( SettingsError error, string words )
    {
        var issue = new ConfigIssue( "/profile/config.json", error );
        var detail = PseudoLocale.Text.Configuration.FileIssue( issue );
        Assert.Contains( "config.json", detail, StringComparison.Ordinal );
        Assert.Contains( PseudoLocale.Expand( words ), detail, StringComparison.Ordinal );
        Assert.StartsWith( "[!!", PseudoLocale.Text.AppNotices.ConfigurationNotApplied( detail ), StringComparison.Ordinal );
        var loaded = new ConfigLoadResult( new( ), issue.Path, issue.Path, [issue] );
        Assert.Same( issue, loaded.FileIssue );
        Assert.Equal( "config.json: " + error, loaded.FileError );
    }
}
