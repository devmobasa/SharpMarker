using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MissingImageDecisionTests
{
    [Fact]
    public void RetryAlsoRequestsAnImageKeptOnlyByADeletedPage( )
    {
        var (session, asset) = DeletedImageSession( );
        var s = Scenario.StartCanvas( session: session );
        s.App.MissingImagesFound( [asset] );
        DocumentDecisionTests.Click( s, "Retry" );

        var request = Assert.Single( s.Effects.OfType<LoadImage>( ) );
        Assert.Equal( asset, request.Asset );
        Assert.True( request.AnySessionReference );
        Assert.Same( session.Document, s.Session.Document );
    }

    [Fact]
    public void AHistoryImageCompletionIsReleasedAfterItsLastReferenceGoes( )
    {
        var (session, asset) = DeletedImageSession( );
        var runtime = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), session );
        runtime.Decisions.MissingImagesFound( [asset] );
        var started = runtime.Decisions.Activate( runtime.Decisions.Current!, 0 );
        var request = Assert.Single( started.Effects.OfType<LoadImage>( ) );
        var histories = session.Histories.RemoveRange( session.Document.DeletedScenes.Select( deleted => deleted.Scene.Id ) );
        var cleared = session with { Document = session.Document with { DeletedScenes = [] }, Histories = histories };
        Assert.True( runtime.Publisher.Publish( cleared ) );

        var result = new ImportedImage( session.Document.Assets[asset], ReadOnlyMemory<byte>.Empty, "Reloaded", request.Scene, ObjectAsset: true )
        {
            AnySessionReference = true
        };
        var completed = runtime.Handle( new Completed( 0, request.Operation, OperationCompletion.Of( result ) ) );

        Assert.DoesNotContain( completed.Effects, effect => effect is InstallImageAsset );
        Assert.Contains( completed.Effects, effect => effect is ReleaseOperationResult );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RetryFindsTheMissingImageEvenOnAnotherPageAndLoadingItEndsTheCard( bool objectImage )
    {
        var (session, asset) = MissingSession( objectImage );
        var original = session.Document.ActiveScene;
        var s = Scenario.StartCanvas( session: session );
        s.App.MissingImagesFound( [asset] );
        s.Command( CommandNames.NewScene );
        Assert.Contains( "1 session images missing", s.DisplayText( ), StringComparison.Ordinal );
        Assert.False( s.App.NoticeToastShown );
        DocumentDecisionTests.Click( s, "Retry" );
        var request = Assert.Single( s.Effects.OfType<LoadImage>( ) );

        Assert.Equal( original, request.Scene );
        Assert.Equal( objectImage ? asset : ( AssetId? ) null, request.Asset );
        Assert.Equal( original, s.Scene.Id );
        Assert.Contains( "recoveries", s.Surfaces );
        s.App.ImageRestored( asset );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Fact]
    public void AnImageRetainedByUndoKeepsItsConditionUntilTheSessionChanges( )
    {
        var (session, asset) = MissingSession( objectImage: true );
        var s = Scenario.StartCanvas( session: session );
        s.App.MissingImagesFound( [asset] );
        s.Command( CommandNames.ClearCanvas );

        Assert.Contains( "recoveries", s.Surfaces );
        s.Command( CommandNames.Undo );
        s.App.ConfigureSessions( new( "drawing", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        DocumentDecisionTests.Click( s, "Open…" );
        var open = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        s.Complete( open, new SessionFileResolved( Session.Create( ), true, true, "Opened" ) );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Fact]
    public void MissingImageFactsAndRetryRebuildInChinese( )
    {
        var (session, asset) = MissingSession( objectImage: false );
        var s = Scenario.StartCanvas( session: session );
        s.App.MissingImagesFound( [asset] );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );

        Assert.Contains( "缺少 1 个会话图像", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( "重试", s.DisplayText( ), StringComparison.Ordinal );
    }

    private static (Session Session, AssetId Asset) DeletedImageSession( )
    {
        var (session, asset) = MissingSession( objectImage: false );
        var deleted = session.Document.Active;
        var current = Scene.Create( "Current" );
        var document = session.Document with
        {
            Scenes = [current],
            DeletedScenes = [new( deleted, 0, DateTimeOffset.UnixEpoch )]
        };

        var histories = session.Histories.Add( current.Id, new( [], [] ) );

        return (session with { Document = document.Activate( current.Id ), Histories = histories }, asset);
    }

    private static (Session Session, AssetId Asset) MissingSession( bool objectImage )
    {
        var session = Session.Create( );
        var asset = new AssetId( new string( 'a', 64 ) );
        var scene = session.Document.Active;
        if ( objectImage )
        {
            ImageShape image = new( )
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = session.Tools.StyleFor( Tool.Image ),
                Asset = asset,
                Size = new( 10, 10 )
            };
            scene = scene with { Shapes = [image] };
        }
        else
        {
            scene = scene with { Background = new ImageBackground( asset ) };
        }

        var document = session.Document with
        {
            Scenes = [scene],
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, 200 ) )
        };

        return (session with { Document = document }, asset);
    }
}
