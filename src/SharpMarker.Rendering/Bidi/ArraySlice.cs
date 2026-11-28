// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
namespace SharpMarker.Rendering.Bidi;

internal readonly struct ArraySlice<T>( T[] data, int start, int length )
{
    internal int Start { get; } = start;

    internal int Length { get; } = length;

    internal bool IsEmpty => Length == 0;

    internal Span<T> Span => data.AsSpan( Start, Length );

    internal ref T this[int index] => ref data[Start + index];

    public static implicit operator ArraySlice<T>( T[] array ) => new( array, 0, array.Length );

    internal ArraySlice<T> Slice( int offset, int count ) => new( data, Start + offset, count );

    internal void Fill( T value ) => Span.Fill( value );
}

internal struct ArrayBuilder<T>
{
    private T[]? _data;

    private const int MinimumCapacity = 4;

    private int _length;

    internal int Length
    {
        get => _length;
        set
        {
            if ( value > (_data?.Length ?? 0) )
            {
                Array.Resize( ref _data, Math.Max( value, Math.Max( MinimumCapacity, (_data?.Length ?? 0) * 2 ) ) );
            }

            _length = value;
        }
    }

    internal ref T this[int index] => ref _data![index];

    internal ArraySlice<T> Add( int count )
    {
        var start = Length;
        Length += count;
        return new( _data!, start, count );
    }

    internal ArraySlice<T> Add( ArraySlice<T> slice )
    {
        var added = Add( slice.Length );
        slice.Span.CopyTo( added.Span );
        return added;
    }

    internal void AddItem( T value )
    {
        var added = Add( 1 );
        added[0] = value;
    }

    internal void Clear( ) => Length = 0;

    internal ArraySlice<T> AsSlice( ) => new( _data!, 0, Length );

    internal ArraySlice<T> AsSlice( int start, int count ) => new( _data!, start, count );
}

internal readonly struct MappedArraySlice<T>( ArraySlice<T> data, ArraySlice<int> map )
    where T : struct
{
    internal int Length => map.Length;

    internal ref T this[int index] => ref data[map[index]];
}
