using System.Collections.Immutable;
using System.Runtime.Versioning;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

public sealed record MacCaptureTarget( uint DisplayId, int PixelWidth, int PixelHeight, int ExcludedProcessId )
{
    public MacCaptureDisplay? ExpectedDisplay { get; init; }

    /// <summary>Eyedropper reads include the preview's displayed ink and chrome. Clean screenshots retain application exclusion.</summary>
    public bool IncludeApplication { get; init; }
}

public static class MacCaptureSupport
{
    public const int MinimumMacMajorVersion = 14;

    [SupportedOSPlatformGuard( OsPlatformNames.MacOsCaptureMinimum )]
    public static bool IsSupported => OperatingSystem.IsMacOSVersionAtLeast( MinimumMacMajorVersion );
}

/// <summary>Upright, tightly packed, opaque BGRA in sRGB. Native images never cross the callback boundary.</summary>
public sealed record MacCaptureFrame( uint DisplayId, int Width, int Height, ImmutableArray<byte> Bgra );

public enum MacCaptureFailure
{
    None, PermissionDenied, Unavailable, DisplayChanged, OverlayUnavailable, NativeFailure
}

public sealed record MacCaptureResult( MacCaptureFrame? Frame = null, MacCaptureFailure Failure = MacCaptureFailure.None );

public interface IMacCaptureBackend
{
    bool HasAccess( );

    bool RequestAccess( );

    Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop );
}

/// <summary>Only explicit actions may request permission; status, authorized capture and construction are passive.</summary>
public sealed class MacScreenCapture( IMacCaptureBackend backend )
{
    public bool HasAccess( ) => backend.HasAccess( );

    /// <summary>Permission setup without a capture deadline. Call only from an explicit user action.</summary>
    public bool RequestAccessExplicit( ) => backend.HasAccess( ) || (backend.RequestAccess( ) && backend.HasAccess( ));

    public Task<MacCaptureResult> CaptureExplicitAsync( MacCaptureTarget target, CancellationToken stop ) => CaptureAsync( target, stop, requestAccess: true );

    /// <summary>A short freeze never opens a permission dialog while its engine deadline runs.</summary>
    public Task<MacCaptureResult> CaptureAuthorizedAsync( MacCaptureTarget target, CancellationToken stop )
    {
        return CaptureAsync( target, stop, requestAccess: false );
    }

    private async Task<MacCaptureResult> CaptureAsync( MacCaptureTarget target, CancellationToken stop, bool requestAccess )
    {
        stop.ThrowIfCancellationRequested( );
        if ( !IsUsableSize( target ) )
        {
            return new( Failure: MacCaptureFailure.DisplayChanged );
        }

        if ( target.ExcludedProcessId != Environment.ProcessId )
        {
            return new( Failure: MacCaptureFailure.OverlayUnavailable );
        }

        if ( !backend.HasAccess( ) && (!requestAccess || !backend.RequestAccess( )) )
        {
            return new( Failure: MacCaptureFailure.PermissionDenied );
        }

        stop.ThrowIfCancellationRequested( );
        // A grant may require relaunch. Never enumerate content while preflight still refuses access.
        if ( !backend.HasAccess( ) )
        {
            return new( Failure: MacCaptureFailure.PermissionDenied );
        }

        var result = await backend
            .CaptureAsync( target, stop )
            .WaitAsync( stop )
            .ConfigureAwait( false );
        stop.ThrowIfCancellationRequested( );
        if ( result.Failure != MacCaptureFailure.None )
        {
            return result with { Frame = null };
        }

        if ( !IsExactFrame( target, result.Frame ) )
        {
            return new( Failure: MacCaptureFailure.DisplayChanged );
        }

        return result;
    }

    internal static bool IsUsableSize( MacCaptureTarget target ) => target.DisplayId != 0 && target.PixelWidth > 0 && target.PixelHeight > 0 &&
        ( long ) target.PixelWidth * target.PixelHeight <= CaptureLimits.MaximumPixels;

    private static bool IsExactFrame( MacCaptureTarget target, MacCaptureFrame? frame ) => frame is not null &&
        frame.DisplayId == target.DisplayId && frame.Width == target.PixelWidth && frame.Height == target.PixelHeight &&
        !frame.Bgra.IsDefault && frame.Bgra.Length == ( long ) frame.Width * frame.Height * CaptureLimits.BytesPerPixel;
}

internal static class CaptureLimits
{
    internal const long MaximumPixels = 64L * 1024 * 1024;

    internal const int BytesPerPixel = 4;
}
