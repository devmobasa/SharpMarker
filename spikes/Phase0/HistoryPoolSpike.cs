using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Spikes;

internal sealed record GeometryDto( ImmutableArray<Point2> Points );

internal sealed record ShapeVersionDto( int Id, string Geometry, int Color );

internal sealed record ChangeDto( string? Before, string? After );

internal sealed record PoolDto(
    ImmutableDictionary<string, GeometryDto> GeometryPool,
    ImmutableDictionary<string, ShapeVersionDto> ShapePool,
    ImmutableArray<ChangeDto> Undo,
    string? Current );

internal sealed record PoolResult( int Points, int Versions, int GeometryPayloads, int PersistedBytes, bool ReplayedRemovalAndStyles );

[JsonSerializable( typeof( PoolDto ) )]
[JsonSerializable( typeof( GeometryDto ) )]
[JsonSerializable( typeof( ShapeVersionDto ) )]
internal partial class PoolJsonContext : JsonSerializerContext;

internal static class HistoryPoolSpike
{
    public static PoolResult Run( )
    {
        var geometry = new GeometryDto( Enumerable
            .Range( 0, 10_000 )
            .Select( i => new Point2( i, i * .01f ) )
            .ToImmutableArray( ) );

        var geometryHash = Hash( JsonSerializer.SerializeToUtf8Bytes( geometry, PoolJsonContext.Default.GeometryDto ) );
        var shapes = ImmutableDictionary.CreateBuilder<string, ShapeVersionDto>( );
        var undo = ImmutableArray.CreateBuilder<ChangeDto>( );
        string? current = null;
        string? original = null;
        for ( var i = 0; i <= 200; i++ )
        {
            var shape = new ShapeVersionDto( 1, geometryHash, i );
            var hash = Hash( JsonSerializer.SerializeToUtf8Bytes( shape, PoolJsonContext.Default.ShapeVersionDto ) );
            shapes.Add( hash, shape );
            if ( i == 0 )
            {
                original = hash;
            }
            else
            {
                undo.Add( new( current, hash ) );
            }

            current = hash;
        }

        undo.Add( new( current, null ) );
        current = null; // Removal must retain its previous version across restart.
        var dto = new PoolDto( ImmutableDictionary<string, GeometryDto>.Empty.Add( geometryHash, geometry ), shapes.ToImmutable( ), undo.ToImmutable( ),
            current );

        var bytes = JsonSerializer.SerializeToUtf8Bytes( dto, PoolJsonContext.Default.PoolDto );
        var loaded = JsonSerializer.Deserialize( bytes, PoolJsonContext.Default.PoolDto ) ?? throw new InvalidOperationException( "No pool document." );
        foreach ( var pair in loaded.ShapePool )
        {
            Benchmark.Require( pair.Key == Hash( JsonSerializer.SerializeToUtf8Bytes( pair.Value, PoolJsonContext.Default.ShapeVersionDto ) ),
                "shape version hash verifies after AOT load" );
        }

        foreach ( var pair in loaded.GeometryPool )
        {
            Benchmark.Require( pair.Key == Hash( JsonSerializer.SerializeToUtf8Bytes( pair.Value, PoolJsonContext.Default.GeometryDto ) ),
                "geometry hash verifies after AOT load" );
        }

        foreach ( var change in loaded.Undo.Reverse( ) )
        {
            Benchmark.Require( current == change.After, "backward replay matches saved state" );
            current = change.Before;
        }

        Benchmark.Require( current == original && loaded.ShapePool[current!].Color == 0, "all undo restores original style and removed shape" );
        foreach ( var change in loaded.Undo )
        {
            Benchmark.Require( current == change.Before, "forward replay matches undo state" );
            current = change.After;
        }

        Benchmark.Require( current is null && loaded.GeometryPool.Count == 1, "redo removal, share one geometry payload" );
        Benchmark.Require( bytes.Length < 16 * 1024 * 1024, "history geometry pool is within the persisted byte cap" );

        return new( geometry.Points.Length, shapes.Count, loaded.GeometryPool.Count, bytes.Length, true );
    }

    private static string Hash( byte[] bytes ) => Convert.ToHexStringLower( SHA256.HashData( bytes ) );
}
