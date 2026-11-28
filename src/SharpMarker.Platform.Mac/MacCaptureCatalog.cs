using System.Collections.Immutable;

namespace SharpMarker.Platform.Mac;

/// <summary>CoreGraphics global logical points: origin at the main display's upper left, Y increasing downwards.</summary>
public readonly record struct MacCaptureBounds( double X, double Y, double Width, double Height );

public sealed record MacCaptureDisplay( uint Id, MacCaptureBounds Bounds, int PixelWidth, int PixelHeight, double Rotation = 0 );

public sealed record MacCaptureWindow( uint Id, int ProcessId, int Layer, double Alpha, MacCaptureBounds Bounds );

/// <summary>Onscreen windows in front-to-back order. No native objects or window titles cross this boundary.</summary>
public sealed record MacDesktopSnapshot( ImmutableArray<MacCaptureDisplay> Displays, ImmutableArray<MacCaptureWindow> Windows, int FrontmostProcessId );

public interface IMacCaptureCatalog
{
    MacDesktopSnapshot Read( );
}
