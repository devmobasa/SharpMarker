using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class EffectContractTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PendingMarkdownRequestsReleaseTheirDeclaredOperation( bool board )
    {
        using var session = new PreviewSession( );
        var policy = session.Controller.State.Operations;
        var slot = board ? OperationSlot.Export : OperationSlot.ShapeClipboard;
        var admission = policy.Admit( slot, UiText.English.Operations );
        Assert.True( admission.Accepted );

        OperationRequest request = new CopyMarkdown( admission.Id, "fixture", 1 );
        if ( board )
        {
            request = new SaveBoardMarkdown( admission.Id, session.Snapshot, [], [], "fixture" ) { PageLabelFormat = "Page {0}" };
        }

        session.Apply( Outcome.With( request ) );

        Assert.False( policy.IsBusy( slot ) );
        Assert.Equal( board ? BoardNotice : CopyNotice, session.Notice );
    }

    [Theory]
    [InlineData( typeof( SetupBackgroundMode ) )]
    [InlineData( typeof( CopyMarkdown ) )]
    [InlineData( typeof( SaveBoardMarkdown ) )]
    public void NewlyMergedFeaturesRemainExplicitlyPending( Type effect )
    {
        Assert.True( PreviewEffectExecutor.Coverage.TryGetValue( effect, out var disposition ) );
        Assert.Equal( MacEffectHandler.Pending, disposition.Handler );
        Assert.NotNull( disposition.Pending );
    }

    [Fact]
    public void EveryConcreteEngineEffectHasAnExplicitMacDisposition( )
    {
        var coverage = PreviewEffectExecutor.Coverage;
        var effects = typeof( Effect ).Assembly.GetTypes( )
            .Where( type => !type.IsAbstract && typeof( Effect ).IsAssignableFrom( type ) )
            .OrderBy( type => type.FullName );

        Assert.Equal( effects, coverage.Keys.OrderBy( type => type.FullName ) );
        Assert.All( coverage.Values, value => Assert.Equal( value.Handler == MacEffectHandler.Pending, value.Pending is not null ) );
    }

    [Fact]
    public void OnboardingEffectsPrepareAnOrdinaryProfileWrite( )
    {
        using var session = new PreviewSession( );
        PreviewSettingsChange? written = null;
        session.SettingsChanged += change => written = change;

        session.Apply( Outcome.With( new SaveOnboarding( OnboardingDocument.Seen ) ) );

        Assert.Equal( OnboardingDocument.Seen, Assert.IsType<PreviewOnboardingChange>( written ).Document );
    }

    [Fact]
    public void PendingOperationReturnsItsDeclaredFailureAndReleasesBusyState( )
    {
        using var session = new PreviewSession( );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
        Assert.True( admission.Accepted );

        session.Apply( Outcome.With( new ColorClipboardRead( admission.Id ) ) );

        Assert.False( policy.IsBusy( OperationSlot.ColorPaste ) );
        Assert.Equal( $"Clipboard access is unavailable in {PreviewBuild.BuildName}.", session.Notice );
    }

    [Fact]
    public void PendingFailureCannotRetireTheSameOperationIdInAReplacementController( )
    {
        using var session = new PreviewSession( );
        var old = session.Controller.State.Operations.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
        session.FeatureUnavailable += _ =>
        {
            session.Restore( session.Snapshot );
            var next = session.Controller.State.Operations.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
            Assert.Equal( old.Id, next.Id );
        };

        session.Apply( Outcome.With( new ColorClipboardRead( old.Id ) ) );

        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.ColorPaste ) );
    }

    [Theory]
    [InlineData( CommandNames.CopyAsMarkdown )]
    [InlineData( CommandNames.SaveBoardMarkdown )]
    [InlineData( CommandNames.PasteAsNotes )]
    public void CommandsTheHostCannotRunAreUnavailableAndSayWhy( string command )
    {
        using var session = new PreviewSession( );
        session.AddTestScene( );

        var availability = session.Controller.Availability( command );

        Assert.False( availability.Available );
        Assert.Equal( "This feature is not available yet", availability.Text );
    }

    [Fact]
    public void EveryMissingFeatureNamesThisBuildInBothLanguages( )
    {
        foreach ( var feature in Enum.GetValues<HostFeature>( ) )
        {
            var english = MacFeatureUnavailable.Describe( feature, UiText.English );
            var chinese = MacFeatureUnavailable.Describe( feature, UiText.SimplifiedChinese );

            Assert.Contains( PreviewBuild.BuildName, english, StringComparison.Ordinal );
            Assert.Contains( PreviewBuild.BuildName, chinese, StringComparison.Ordinal );
            Assert.DoesNotContain( "Mac", english.Replace( PreviewBuild.BuildName, "", StringComparison.Ordinal ), StringComparison.Ordinal );
            Assert.DoesNotContain( "(", english, StringComparison.Ordinal );
        }
    }

    private static string CopyNotice => $"Copy as Markdown is unavailable in {PreviewBuild.BuildName}.";

    private static string BoardNotice => $"Save board as Markdown is unavailable in {PreviewBuild.BuildName}.";
}
