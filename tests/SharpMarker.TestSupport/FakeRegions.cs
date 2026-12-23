using System.Buffers.Binary;

namespace SharpMarker.TestSupport;

/// <summary>The rectangles of the client's <c>wl_region</c> objects, separate from the surfaces that use them.</summary>
internal sealed class FakeRegions
{
    private readonly Dictionary<uint, List<(int X, int Y, int Width, int Height)>> _rectangles = [];

    internal bool IsEmpty( uint region ) => !_rectangles.TryGetValue( region, out var rectangles ) || rectangles.Count == 0;

    internal void Update( uint region, bool add, ReadOnlySpan<byte> args )
    {
        var x = BinaryPrimitives.ReadInt32LittleEndian( args );
        var y = BinaryPrimitives.ReadInt32LittleEndian( args[4..] );
        var width = BinaryPrimitives.ReadInt32LittleEndian( args[8..] );
        var height = BinaryPrimitives.ReadInt32LittleEndian( args[12..] );
        if ( width <= 0 || height <= 0 )
        {
            return;
        }

        if ( !_rectangles.TryGetValue( region, out var rectangles ) )
        {
            rectangles = [];
            _rectangles[region] = rectangles;
        }

        if ( add )
        {
            rectangles.Add( (x, y, width, height) );

            return;
        }

        var remaining = new List<(int X, int Y, int Width, int Height)>( );
        foreach ( var rectangle in rectangles )
        {
            var left = Math.Max( x, rectangle.X );
            var top = Math.Max( y, rectangle.Y );
            var right = Math.Min( x + width, rectangle.X + rectangle.Width );
            var bottom = Math.Min( y + height, rectangle.Y + rectangle.Height );
            if ( left >= right || top >= bottom )
            {
                remaining.Add( rectangle );

                continue;
            }

            if ( rectangle.Y < top )
            {
                remaining.Add( (rectangle.X, rectangle.Y, rectangle.Width, top - rectangle.Y) );
            }

            if ( bottom < rectangle.Y + rectangle.Height )
            {
                remaining.Add( (rectangle.X, bottom, rectangle.Width, rectangle.Y + rectangle.Height - bottom) );
            }

            if ( rectangle.X < left )
            {
                remaining.Add( (rectangle.X, top, left - rectangle.X, bottom - top) );
            }

            if ( right < rectangle.X + rectangle.Width )
            {
                remaining.Add( (right, top, rectangle.X + rectangle.Width - right, bottom - top) );
            }
        }

        _rectangles[region] = remaining;
    }
}
