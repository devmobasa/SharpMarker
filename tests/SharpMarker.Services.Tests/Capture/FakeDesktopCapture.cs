using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

/// <summary>Direct capture that answers with a fixed result and counts its calls.</summary>
internal sealed class FakeDesktopCapture( DirectCaptureResult result ) : IDesktopCapture
{
    public bool Available { get; init; } = true;

    internal int Calls { get; private set; }

    /// <summary>Opaque pixels of one colour, as direct capture gives them.</summary>
    internal static RasterPixels Solid( int width, int height, byte blue, byte green, byte red )
    {
        var bytes = new byte[width * height * 4];
        for ( var index = 0; index < bytes.Length; index += 4 )
        {
            (bytes[index], bytes[index + 1], bytes[index + 2], bytes[index + 3]) = (blue, green, red, 255);
        }

        return new( width, height, bytes );
    }

    /// <summary>Results for other outputs by name; the overlay's output, unnamed, answers with the constructor's result.</summary>
    internal Dictionary<string, DirectCaptureResult> Outputs { get; } = [];

    internal List<string?> Requested { get; } = [];

    public Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
    {
        stop.ThrowIfCancellationRequested( );
        Calls++;
        Requested.Add( output );

        return Task.FromResult( output is not null && Outputs.TryGetValue( output, out var named ) ? named : result );
    }
}
