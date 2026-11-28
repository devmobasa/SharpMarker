using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Sessions;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DamagedSessionCopyConsentTests
{
    [Fact]
    public void OpeningReviewOrKeepingCopiesNeverRequestsDeletion( )
    {
        var (scenario, copies) = OpenReview( );

        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Contains( Labels( scenario ), label => label.Contains( "only recovery content", StringComparison.Ordinal ) );
        Assert.Contains( copies.Copies[0].Path, string.Join( "", Labels( scenario ) ), StringComparison.Ordinal );
        scenario.Key( TestKeys.Enter );

        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Contains( Labels( scenario ), label => label.Contains( "private pages", StringComparison.Ordinal ) );
    }

    [Fact]
    public void OnlyAnExplicitDeletePressRequestsTheCopiesThatWereShown( )
    {
        var (scenario, copies) = OpenReview( );
        Click( scenario, "Delete listed copies" );

        var request = Assert.Single( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.RemoveDamagedCopies, request.Action );
        Assert.Same( copies, request.DamagedCopies );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, true )]
    public void UnverifiedCopiesOrDisabledSavingPreventDeletion( bool saving, bool readFailed )
    {
        var (scenario, _) = OpenReview( saving, readFailed );
        Click( scenario, "Delete listed copies" );

        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Contains( scenario.App.Build( ), node => node.Payload is WidgetVisual { Label: "Delete listed copies", Enabled: false } );
    }

    [Theory]
    [InlineData( TestKeys.Enter )]
    [InlineData( TestKeys.Space )]
    public void KeyboardConfirmationRequiresChoosingDeleteAndIgnoresRepeat( string key )
    {
        var (scenario, _) = OpenReview( );
        scenario.Key( TestKeys.Tab );
        scenario.Key( "Shift+Tab" );
        Assert.Contains( scenario.App.Build( ), node => node.Payload is WidgetVisual { Label: "Keep copies", Focused: true } );
        scenario.Key( "Shift+Tab" );
        scenario.Key( key, repeat: true );
        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );

        scenario.Key( key );

        Assert.Single( scenario.Effects.OfType<SessionFileRequest>( ) );
    }

    [Fact]
    public void EscapeAndOutsidePressKeepCopiesAndTheirPersistentNotice( )
    {
        var (scenario, _) = OpenReview( );
        scenario.Key( TestKeys.Escape );
        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Contains( "session-damaged-copy-notice", scenario.Surfaces );
        Click( scenario, "Review damaged copies…" );
        scenario.Press( 1, 1 ).Release( );

        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.DoesNotContain( "session-damaged-copies", scenario.Surfaces );
        Assert.Contains( "session-damaged-copy-notice", scenario.Surfaces );
    }

    [Fact]
    public void AnOpenConfirmationNeverAddsCopiesArrivingAfterItOpened( )
    {
        var (scenario, shown) = OpenReview( );
        var added = new DamagedSessionCopy( "/state/drawing.wayscriber.damaged-1123456789abcdef0123456789abcdef", shown.Copies[0].Identity );
        var changed = shown with { Copies = shown.Copies.Add( added ) };
        scenario.App.ConfigureSessions( new( "drawing", FileOperationsAvailable: true ) { DamagedCopies = changed } );

        Click( scenario, "Delete listed copies" );

        var request = Assert.Single( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Same( shown, request.DamagedCopies );
        Assert.DoesNotContain( added, request.DamagedCopies.Copies );
    }

    [Fact]
    public void ChangingSessionsClosesTheOldConfirmation( )
    {
        var (scenario, old) = OpenReview( );
        var changed = old with { SessionPath = "/state/other.wayscriber" };

        scenario.App.ConfigureSessions( new( "other", FileOperationsAvailable: true ) { DamagedCopies = changed } );

        Assert.DoesNotContain( "session-damaged-copies", scenario.Surfaces );
        Assert.Contains( "session-damaged-copy-notice", scenario.Surfaces );
        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
    }

    [Fact]
    public void AFailedRefreshDisablesAnAlreadyOpenConfirmation( )
    {
        var (scenario, copies) = OpenReview( );
        var failed = copies with { ReadFailed = true };
        scenario.App.ConfigureSessions( new( "drawing", FileOperationsAvailable: true ) { DamagedCopies = failed } );

        Click( scenario, "Delete listed copies" );

        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
        Assert.Contains( scenario.App.Build( ), node => node.Payload is WidgetVisual { Label: "Delete listed copies", Enabled: false } );
    }

    [Fact]
    public void EveryListedPathCanBeReachedOnASmallViewport( )
    {
        var scenario = Scenario.Start( new AppConfig { Toolbar = new( ) { Visible = false } }, size: new( 320, 240 ) );
        var identity = new FileIdentity( 1, 20, 1, 0, 10, 1 );
        var copies = Enumerable.Range( 0, 20 )
            .Select( index => new DamagedSessionCopy( $"/state/drawing.wayscriber.damaged-{index:D32}", identity ) )
            .ToImmutableArray( );
        var info = new DamagedSessionCopies( "/state/drawing.wayscriber", copies );
        scenario.App.ConfigureSessions( new( "drawing", FileOperationsAvailable: true ) { DamagedCopies = info } );
        Click( scenario, scenario.App.UiText.Decisions.ReviewCopies );
        var seen = new HashSet<string>( StringComparer.Ordinal );

        for ( var page = 0; page < copies.Length; page++ )
        {
            seen.UnionWith( Labels( scenario ) );
            scenario.Key( TestKeys.PageDown );
        }

        Assert.All( copies, copy => Assert.Contains( copy.Path, seen ) );
        Assert.Empty( scenario.Effects.OfType<SessionFileRequest>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void StorageOnlyCompletionAcknowledgesTheRevisionWithoutReplacingTheDrawing( bool success )
    {
        var (scenario, _) = OpenReview( );
        var drawing = scenario.Session;
        var view = scenario.App.State.Viewport;
        Click( scenario, "Delete listed copies" );
        var request = Assert.Single( scenario.Effects.OfType<SessionFileRequest>( ) );

        scenario.Complete( request, new SessionFileResolved( null, true, success, "cleanup result" ) );

        Assert.Single( scenario.Effects.OfType<SessionFileAccepted>( ) );
        Assert.Same( drawing, scenario.Session );
        Assert.Equal( view, scenario.App.State.Viewport );
    }

    private static (Scenario Scenario, DamagedSessionCopies Copies) OpenReview( bool saving = true, bool readFailed = false )
    {
        var scenario = Scenario.Start( new AppConfig { Session = new( ) { Save = saving } } );
        var identity = new FileIdentity( 1, 20, 1, 0, 10, 1 );
        var path = "/state/drawing.wayscriber.damaged-0123456789abcdef0123456789abcdef";
        var copies = new DamagedSessionCopies( "/state/drawing.wayscriber", [new( path, identity )], readFailed );
        scenario.App.ConfigureSessions( new( "drawing", FileOperationsAvailable: true ) { DamagedCopies = copies } );
        scenario.Command( CommandNames.OpenSessionPanel );
        Click( scenario, "Review damaged copies…" );

        return (scenario, copies);
    }

    private static IEnumerable<string> Labels( Scenario scenario ) => scenario
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Select( visual => visual.Label );

    private static void Click( Scenario scenario, string label )
    {
        var node = scenario
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label );

        scenario
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }
}
