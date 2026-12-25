using System.Runtime.Versioning;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

/// <summary>Public ScreenCaptureKit screenshot API. Native objects live only in the callback that borrows them.</summary>
[SupportedOSPlatform( OsPlatformNames.MacOsCaptureMinimum )]
public sealed partial class MacScreenCaptureBackend : IMacCaptureBackend
{
    public bool HasAccess( ) => Preflight( );

    public bool RequestAccess( ) => Request( );

    public Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop )
    {
        return Task.Run( ( ) => BeginCapture( target, stop ), stop );
    }

    private static Task<MacCaptureResult> BeginCapture( MacCaptureTarget target, CancellationToken stop )
    {
        var completion = new TaskCompletionSource<MacCaptureResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        try
        {
            stop.ThrowIfCancellationRequested( );
            if ( !Preflight( ) )
            {
                return Task.FromResult( new MacCaptureResult( Failure: MacCaptureFailure.PermissionDenied ) );
            }

            _ = Framework.Value;
            var geometry = ReadGeometry( target.DisplayId );
            if ( !MatchesTarget( geometry, target ) )
            {
                return Task.FromResult( new MacCaptureResult( Failure: MacCaptureFailure.DisplayChanged ) );
            }

            WithPool( ( ) => WithBlock( ( content, error ) =>
                ReceiveContent( target, geometry, content, error, completion, stop ), block =>
                EnumerateContent( Class( "SCShareableContent" ), Sel( "getShareableContentExcludingDesktopWindows:onScreenWindowsOnly:completionHandler:" ),
                    0, 0, block ), error => CompleteFailure( completion, error, stop ) ) );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            CompleteFailure( completion, error, stop );
        }

        return completion.Task.WaitAsync( stop );
    }

    private static void ReceiveContent( MacCaptureTarget target, DisplayGeometry? geometry, nint content, nint error,
        TaskCompletionSource<MacCaptureResult> completion, CancellationToken stop )
    {
        if ( stop.IsCancellationRequested )
        {
            completion.TrySetCanceled( stop );

            return;
        }

        if ( error != 0 || content == 0 )
        {
            completion.TrySetResult( NativeFailure( ) );

            return;
        }

        WithPool( ( ) => StartScreenshot( target, geometry, content, completion, stop ) );
    }

    private static void StartScreenshot( MacCaptureTarget target, DisplayGeometry? geometry, nint content,
        TaskCompletionSource<MacCaptureResult> completion, CancellationToken stop )
    {
        var display = FindById( Get( content, Sel( "displays" ) ), "displayID", target.DisplayId );
        if ( display == 0 || geometry != ReadGeometry( target.DisplayId ) )
        {
            completion.TrySetResult( new( Failure: MacCaptureFailure.DisplayChanged ) );

            return;
        }

        var excluded = Get( Class( "NSMutableArray" ), Sel( "new" ) );
        try
        {
            if ( !target.IncludeApplication )
            {
                var application = FindById( Get( content, Sel( "applications" ) ), "processID", checked(( uint ) target.ExcludedProcessId) );
                if ( application == 0 )
                {
                    completion.TrySetResult( new( Failure: MacCaptureFailure.OverlayUnavailable ) );

                    return;
                }

                // Clean capture excludes both ink and controls across window changes; sampling keeps the displayed composite.
                SendObject( excluded, Sel( "addObject:" ), application );
            }

            CaptureFiltered( target, geometry, display, excluded, completion, stop );
        }
        finally
        {
            Release( excluded );
        }
    }

    private static void CaptureFiltered( MacCaptureTarget target, DisplayGeometry? geometry, nint display, nint excluded,
        TaskCompletionSource<MacCaptureResult> completion, CancellationToken stop )
    {
        var empty = Get( Class( "NSArray" ), Sel( "array" ) );
        var filter = InitFilter( Get( Class( "SCContentFilter" ), Sel( "alloc" ) ),
            Sel( "initWithDisplay:excludingApplications:exceptingWindows:" ), display, excluded, empty );
        var configuration = Get( Class( "SCStreamConfiguration" ), Sel( "new" ) );
        try
        {
            var rect = GetRect( filter, Sel( "contentRect" ) );
            var scale = GetFloat( filter, Sel( "pointPixelScale" ) );
            if ( !IsExactFilter( target, rect, scale ) )
            {
                completion.TrySetResult( new( Failure: MacCaptureFailure.DisplayChanged ) );

                return;
            }

            SetInteger( configuration, Sel( "setWidth:" ), target.PixelWidth );
            SetInteger( configuration, Sel( "setHeight:" ), target.PixelHeight );
            SetInteger( configuration, Sel( "setCaptureResolution:" ), NativeNames.BestResolution );
            SetBoolean( configuration, Sel( "setShowsCursor:" ), 0 );
            SetBoolean( configuration, Sel( "setScalesToFit:" ), 0 );

            // New configurations default to SDR. No audio or HDR capture is enabled.
            WithBlock( ( image, error ) => ReceiveImage( target, geometry, image, error, completion, stop ), block =>
                Screenshot( Class( "SCScreenshotManager" ), Sel( "captureImageWithFilter:configuration:completionHandler:" ), filter, configuration, block ),
                error => CompleteFailure( completion, error, stop ) );
        }
        finally
        {
            Release( configuration );
            Release( filter );
        }
    }

    private static void ReceiveImage( MacCaptureTarget target, DisplayGeometry? geometry, nint image, nint error,
        TaskCompletionSource<MacCaptureResult> completion, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( error != 0 || image == 0 )
        {
            completion.TrySetResult( NativeFailure( ) );

            return;
        }

        if ( geometry != ReadGeometry( target.DisplayId ) || !MatchesImage( target, image ) )
        {
            completion.TrySetResult( new( Failure: MacCaptureFailure.DisplayChanged ) );

            return;
        }

        var frame = CopyImage( target, image );
        stop.ThrowIfCancellationRequested( );
        completion.TrySetResult( new( frame ) );
    }

    private static MacCaptureResult NativeFailure( ) => new( Failure: Preflight( ) ? MacCaptureFailure.NativeFailure : MacCaptureFailure.PermissionDenied );

    private static void CompleteFailure( TaskCompletionSource<MacCaptureResult> completion, Exception error, CancellationToken stop )
    {
        if ( stop.IsCancellationRequested )
        {
            completion.TrySetCanceled( stop );
        }
        else
        {
            Console.Error.WriteLine( "ScreenCaptureKit failed: " + error.Message );
            completion.TrySetResult( NativeFailure( ) );
        }
    }

    private static bool IsExactFilter( MacCaptureTarget target, NativeRect rect, float scale ) =>
        double.IsFinite( scale ) && scale > 0 && rect.Width * scale == target.PixelWidth && rect.Height * scale == target.PixelHeight;

    private static bool MatchesTarget( DisplayGeometry? geometry, MacCaptureTarget target ) => geometry is not null &&
        geometry.Width == target.PixelWidth && geometry.Height == target.PixelHeight && MatchesExpectedDisplay( geometry, target.ExpectedDisplay );

    private static bool MatchesExpectedDisplay( DisplayGeometry geometry, MacCaptureDisplay? expected ) => expected is null ||
        geometry.Bounds == new NativeRect( expected.Bounds.X, expected.Bounds.Y, expected.Bounds.Width, expected.Bounds.Height ) &&
        geometry.Rotation == expected.Rotation;

    private static nint FindById( nint array, string selector, uint id )
    {
        var count = GetInteger( array, Sel( "count" ) );
        for ( nint index = 0; index < count; index++ )
        {
            var item = GetAt( array, Sel( "objectAtIndex:" ), index );
            if ( GetUInt( item, Sel( selector ) ) == id )
            {
                return item;
            }
        }

        return 0;
    }

    private static void WithPool( Action action )
    {
        var pool = Get( Class( "NSAutoreleasePool" ), Sel( "new" ) );
        try
        {
            action( );
        }
        finally
        {
            Send( pool, Sel( "drain" ) );
        }
    }
}
