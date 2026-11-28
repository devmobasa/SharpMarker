namespace SharpMarker.Domain;

/// <summary>Managed BGRA premultiplied sRGB pixels; a worker transfers bytes, never a native image.</summary>
public readonly record struct RasterPixels( int Width, int Height, ReadOnlyMemory<byte> Bgra );
