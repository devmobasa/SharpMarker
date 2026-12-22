using System.Collections.Immutable;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Capture;

/// <summary>
/// A video encoder an MP4 replay may be made with, and how it is asked for good quality. Not every ffmpeg has x264: a distribution that
/// leaves patented formats out ships one with OpenH264, or with neither.
/// </summary>
internal sealed record ReplayVideoEncoder( string Name, ImmutableArray<string> Quality )
{
    /// <summary>How ffmpeg says that it was built without the encoder asked for.</summary>
    private const string Unknown = "Unknown encoder";

    /// <summary>How ffmpeg says that it has the encoder but could not start it, as with an OpenH264 whose library is an empty stand-in.</summary>
    private const string NotOpened = "Error while opening encoder";

    private static readonly ReplayVideoEncoder X264 = new( "libx264", ["-preset", "veryfast", "-crf", "23"] );

    /// <summary>OpenH264 has no constant quality, so it gets a rate that keeps thin lines clean at 1080p.</summary>
    private static readonly ReplayVideoEncoder OpenH264 = new( "libopenh264", ["-b:v", "5M"] );

    /// <summary>The older MPEG-4 Part 2, which ffmpeg carries itself: larger files, but every desktop player shows them.</summary>
    private static readonly ReplayVideoEncoder Mpeg4 = new( "mpeg4", ["-q:v", "4"] );

    /// <summary>Best first. A later one is tried only when ffmpeg cannot use the ones before it.</summary>
    internal static readonly ImmutableArray<ReplayVideoEncoder> InOrder = [X264, OpenH264, Mpeg4];

    /// <summary>The encoders of the H.264 format, which plays everywhere.</summary>
    internal static readonly ImmutableArray<string> H264Names = [X264.Name, OpenH264.Name];

    /// <summary>Whether ffmpeg failed because it cannot use the encoder, so that another one may still work.</summary>
    internal static bool IsUnusable( ProcessResult result ) => result is { Success: false, Failure: null } &&
        (result.Error.Contains( Unknown, StringComparison.Ordinal ) || result.Error.Contains( NotOpened, StringComparison.Ordinal ));
}
