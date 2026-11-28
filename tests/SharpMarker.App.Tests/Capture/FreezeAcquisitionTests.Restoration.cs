using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Theory]
    [InlineData( "redaction", "success" )]
    [InlineData( "redaction", "failure" )]
    [InlineData( "redaction", "cancel" )]
    [InlineData( "redaction", "busy" )]
    [InlineData( "redaction", "raw" )]
    [InlineData( "zoom", "success" )]
    [InlineData( "zoom", "failure" )]
    [InlineData( "zoom", "cancel" )]
    [InlineData( "zoom", "busy" )]
    [InlineData( "zoom", "raw" )]
    [InlineData( "freeze", "success" )]
    [InlineData( "freeze", "failure" )]
    [InlineData( "freeze", "cancel" )]
    [InlineData( "freeze", "busy" )]
    [InlineData( "freeze", "raw" )]
    public void AFreezeRestoresOnlyWhenItsPixelsOrFailureAreInstalled( string source, string result )
    {
        using var fixture = new FreezeFixture( );
        var request = fixture.Request( source );
        var acquired = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var deliver = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var png = ScenePngBuilder.Image( 800, 600, PngColor.Rgba, ( _, _ ) => SKColors.Cyan );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        Task<int>? occupied = null;
        FrozenCaptured? frozen = null;

        async Task<OperationCompletion<FrozenCaptured>> Work( CancellationToken stop )
        {
            await fixture
                .Acquisition( request.Operation )
                .PixelsAcquired( stop );

            acquired.SetResult( );
            await deliver.Task.WaitAsync( stop );

            if ( result is "success" or "busy" )
            {
                var completion = fixture.Frozen( request.Scene, png, stop );
                completion.TryGetValue( out frozen );

                return completion;
            }

            if ( result == "raw" )
            {
                var bgra = new byte[800 * 600 * 4];
                for ( var at = 0; at < bgra.Length; at += 4 )
                {
                    bgra[at] = 255;
                    bgra[at + 1] = 255;
                    bgra[at + 3] = 255;
                }

                frozen = FreezeFixture.Raw( request.Scene, new( 800, 600, bgra ) );

                return frozen;
            }

            return new OperationFailure( "Unreadable capture" );
        }

        try
        {
            // A raw capture needs no codec, so it freezes while another decode holds the codec.
            if ( result is "busy" or "raw" )
            {
                occupied = fixture.OccupyCodec( entered, release );
                Assert.True( entered.Wait( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
            }

            fixture.Begin( request, Work );
            fixture.PumpUntil( ( ) => acquired.Task.IsCompleted );
            Assert.Null( fixture.Overlay.ShownPixel( new( 500, 300 ) ) );
            Assert.Null( fixture.Controller.State.Viewport.Frozen );
            if ( result == "cancel" )
            {
                fixture.Cancel( source );
            }
            else
            {
                deliver.SetResult( );
            }

            fixture.PumpUntil( ( ) =>
                !fixture.Controller.State.Operations.IsBusy( source == "redaction" ? OperationSlot.RedactionFreeze : OperationSlot.ZoomFreeze ) &&
                fixture.Overlay.ShownPixel( new( 500, 300 ) ) is not null );

            if ( result is "success" or "raw" )
            {
                Assert.NotNull( frozen );
                Assert.Equal( frozen.Background, fixture.Controller.State.Viewport.Frozen );
                if ( source == "freeze" )
                {
                    Assert.Equal( 1, fixture.Controller.State.Viewport.Zoom );
                }

                Assert.Equal( new Rgba( 0, 255, 255 ), fixture.Overlay.ShownPixel( new( 500, 300 ) ) );
                Assert.Equal( new Rgba( 0, 255, 255 ), fixture.Overlay.ShownPixel( new( 250, 340 ) ) );
                using var frozenPng = SKBitmap.Decode( Assert
                    .NotNull( fixture.FrozenPng( ) )
                    .ToArray( ) );

                Assert.Equal( SKColors.Cyan, frozenPng.GetPixel( 400, 300 ) );
            }
            else
            {
                Assert.Null( fixture.Controller.State.Viewport.Frozen );
                Assert.Equal( new Rgba( 0, 0, 0, 0 ), fixture.Overlay.ShownPixel( new( 500, 300 ) ) );
            }
        }
        finally
        {
            release.Set( );
            deliver.TrySetResult( );
            if ( occupied is not null )
            {
                Assert.True( SpinWait.SpinUntil( ( ) => occupied.IsCompleted, TimeSpan.FromSeconds( 2 ) ) );
                Assert.Null( occupied.Exception );
            }
        }
    }
}
