using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The owner accepts only the payload type a slot declares and hands every other payload to the executor to dispose.</summary>
public sealed class OperationCompletionTests
{
    private const string Refused = "Operation failed; the drawing was retained";

    [Fact]
    public void AMismatchedPayloadIsRefusedAndTheSlotEndsAsAFailureNotASuccess( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ReviewCanvasPng );

        var preparation = Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );
        var wrong = OperationCompletion.Of( new OperationMessage( "Copied 400 × 300" ) );
        s.Complete( preparation.Operation, wrong );

        var refused = Assert.Single( s.Effects.OfType<RefusedOperationResult>( ) );
        Assert.Same( wrong, refused.Result );
        Assert.Equal( OperationSlot.Review, refused.Slot );
        Assert.Equal( preparation.Operation, refused.Operation );
        Assert.Equal( Refused, s.App.State.Notices.Text );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.Review ) );
    }

    [Fact]
    public void ARefusedPayloadIsOwnedByItsEffectAndDisposedAtMostOnce( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.SaveCanvasPng );

        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        var payload = new CountedPayload( );
        s.Complete( export.Operation, OperationCompletion.Of( payload ) );

        var refused = Assert.Single( s.Effects.OfType<RefusedOperationResult>( ) );
        Assert.Equal( 0, payload.Disposals );
        refused.Result.Dispose( );
        refused.Result.Dispose( );
        Assert.Equal( 1, payload.Disposals );
    }

    [Fact]
    public void ARefusedRedactionFreezeStillFallsBackToSecure( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 220, 200 )
            .Move( 320, 260 )
            .Release( );

        var freeze = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( freeze.Operation, OperationCompletion.Of( new OperationMessage( "Frozen" ) ) );

        Assert.Single( s.Effects.OfType<RefusedOperationResult>( ) );
        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) )
            .Mode );

        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );
    }

    [Fact]
    public void StaleAndLateCompletionsAreReleasedWithoutReachingTheirHandler( )
    {
        var s = Scenario.Start( );
        var first = Assert.Single( s
            .App.DecodeBackground( new( new string( 'a', 64 ) ) )
            .Effects.OfType<DecodeBackgroundImage>( ) );

        s.App.DecodeBackground( new( new string( 'b', 64 ) ) );
        var replaced = new CountedDecode( first.Asset );
        s.Complete( first, replaced );

        var zoom = Assert.Single( s
            .Command( CommandNames.ZoomIn )
            .Effects.OfType<CaptureBackground>( ) );

        s.Advance( 4_001 );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        s.Complete( zoom, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

        var released = s
            .Effects.OfType<ReleaseOperationResult>( )
            .ToArray( );

        Assert.Equal( 2, released.Length );
        Assert.DoesNotContain( s.Effects, effect => effect is InstallBackgroundPixels or InstallFrozenAsset or RefusedOperationResult );
        Assert.Null( s.App.State.Viewport.Frozen );
        released[0]
            .Result.Dispose( );

        released[0]
            .Result.Dispose( );

        Assert.Equal( 1, replaced.Disposals );
    }

    [Fact]
    public void ACopiedSelectionImageAndAClosedChooserAreToldAsTheirNotices( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CopyShapesImage );

        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, OperationCompletion<ShapeClipboardResult>.Noted( "Selection image copied" ) );
        Assert.Equal( "Selection image copied", s.App.State.Notices.Text );

        s.Key( TestKeys.CtrlAltI );
        var insert = Assert.Single( s.Effects.OfType<InsertImageFile>( ) );
        s.Complete( insert, OperationCompletion<ShapeClipboardResult>.Noted( "Import canceled" ) );
        Assert.Equal( "Import canceled", s.App.State.Notices.Text );
        Assert.DoesNotContain( s.Effects, effect => effect is RefusedOperationResult );
    }

    [Fact]
    public void ALiveZoomFreezeForAnotherSceneIsReleasedWithoutTheGenericCompletedNotice( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        var freeze = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var notice = s.App.State.Notices.Text;
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        s.Complete( freeze, new FrozenCaptured( new SceneId( Guid.NewGuid( ) ), new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Single( s.Effects.OfType<ReleaseOperationResult>( ) );
        Assert.DoesNotContain( s.Effects, effect => effect is InstallFrozenAsset );
    }

    private sealed class CountedPayload : IDisposable
    {
        internal int Disposals { get; private set; }

        public void Dispose( ) => Disposals++;
    }

    private sealed record CountedDecode( AssetId Asset ) : BackgroundDecodeResult( Asset ), IDisposable
    {
        internal int Disposals { get; private set; }

        public void Dispose( ) => Disposals++;
    }
}
