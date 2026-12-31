using System.Collections.Immutable;
using System.Text.Json;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Services.Wire;

namespace Wayscriber.Services.Persistence;

public sealed record HistoryWarning( SceneId? Scene, string Reason );

internal static class HistoryCodec
{
    internal const int MaxSteps = 50;

    internal const long MaxBytes = 16 * 1024 * 1024;

    private static readonly long EarliestTime = DateTimeOffset.MinValue.ToUnixTimeMilliseconds( );

    private static readonly long LatestTime = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds( );

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    internal sealed record CapturedHistory( Dictionary<string, byte[]> ShapePool, HashSet<string> ReferencedGeometry,
        Dictionary<Guid, CapturedHistoryScene> Scenes );

    internal sealed record CapturedHistoryScene( StepDto[] Undo, StepDto[] Redo );

    private sealed record Candidate( StepDto Step, HashSet<string> Versions );

    private sealed record Deck( Guid Id, List<Candidate> Undo, List<Candidate> Redo );

    internal static CapturedHistory Capture( Session session, Func<Shape, ShapeDto> pack, Dictionary<string, byte[]> geometryBytes, int maximumSteps )
    {
        var budget = new VersionBudget( geometryBytes );
        var cache = new Dictionary<Shape, string>( ReferenceEqualityComparer.Instance );

        string Version( Shape shape )
        {
            if ( cache.TryGetValue( shape, out var known ) )
            {
                return known;
            }

            var dto = pack( shape );
            var bytes = JsonSerializer.SerializeToUtf8Bytes( dto, SessionJson.Default.ShapeDto );
            var hash = WireHash.Of( bytes );
            budget.Register( hash, dto, bytes );
            cache.Add( shape, hash );

            return hash;
        }

        Candidate Step( HistoryStep step )
        {
            var diff = SceneDiff.Between( step.Before, step.After, Kinds );
            var changes = new List<ChangeDto>( );
            var refs = new HashSet<string>( StringComparer.Ordinal );

            string Ref( Shape shape )
            {
                var hash = Version( shape );
                refs.Add( hash );

                return hash;
            }

            foreach ( var item in diff.Added )
            {
                changes.Add( new AddDto( item.Index, Ref( item.Shape ) ) );
            }

            foreach ( var item in diff.Removed )
            {
                changes.Add( new RemoveDto( item.Index, Ref( item.Shape ) ) );
            }

            foreach ( var item in diff.Replaced )
            {
                changes.Add( new ReplaceDto( Ref( item.Before ), Ref( item.After ) ) );
            }

            if ( !diff.BeforeOrder.IsEmpty || !diff.AfterOrder.IsEmpty )
            {
                changes.Add( new OrderDto( diff
                    .BeforeOrder.Select( id => id.Value )
                    .ToArray( ), diff
                    .AfterOrder.Select( id => id.Value )
                    .ToArray( ) ) );
            }

            if ( diff.Before != diff.After )
            {
                changes.Add( new PageMetadataDto( Metadata( diff.Before ), Metadata( diff.After ) ) );
            }

            budget.Retain( refs );

            return new( Packed( step, changes ), refs );
        }

        var decks = new List<Deck>( );
        foreach ( var scene in session.Document.AllScenes( ) )
        {
            var history = session.Histories.GetValueOrDefault( scene.Id, SceneHistory.Empty );
            var undo = history
                .Undo.TakeLast( maximumSteps )
                .ToList( );

            var redo = history
                .Redo.TakeLast( maximumSteps )
                .ToList( );

            CheckChain( scene, undo, undo: true, session.Document.Assets );
            CheckChain( scene, redo, undo: false, session.Document.Assets );
            decks.Add( new( scene.Id.Value, undo
                .Select( Step )
                .ToList( ), redo
                .Select( Step )
                .ToList( ) ) );
        }

        var cursor = 0;
        while ( budget.Bytes > MaxBytes )
        {
            var deck = decks[cursor++ % decks.Count];
            var steps = deck.Undo.Count > 0 ? deck.Undo : deck.Redo;
            if ( steps.Count == 0 )
            {
                continue;
            }

            budget.Release( steps[0].Versions );
            steps.RemoveAt( 0 );
        }

        static StepDto[] Steps( List<Candidate> steps ) => steps
            .Select( step => step.Step )
            .ToArray( );

        return new( budget.Pool( ), budget.ReferencedGeometry( ),
            decks.ToDictionary( deck => deck.Id, deck => new CapturedHistoryScene( Steps( deck.Undo ), Steps( deck.Redo ) ) ) );
    }

    private static StepDto Packed( HistoryStep step, List<ChangeDto> changes ) =>
        new( step.Label, changes.ToArray( ), step.At?.ToUnixTimeMilliseconds( ), step.MarksStart ? true : null, step.MarksEnd ? true : null );

    /// <summary>A step's time; one no date can hold reads as no time, as it costs the replay a range and not the step.</summary>
    private static DateTimeOffset? Time( long? milliseconds )
    {
        if ( milliseconds is not { } value || value < EarliestTime || value > LatestTime )
        {
            return null;
        }

        return DateTimeOffset.FromUnixTimeMilliseconds( value );
    }

    private static void CheckChain( Scene scene, List<HistoryStep> steps, bool undo, ImmutableDictionary<AssetId, AssetInfo> assets )
    {
        foreach ( var step in steps
                     .AsEnumerable( )
                     .Reverse( ) )
        {
            var from = undo ? step.After : step.Before;
            var to = undo ? step.Before : step.After;
            if ( !SceneEquality.Equivalent( scene, from, Kinds ) || to.Id != scene.Id || !Valid( to, assets ) )
            {
                throw new ArgumentException( "Invalid history snapshot chain." );
            }

            scene = to;
        }
    }

    internal static (Session Session, ImmutableArray<HistoryWarning> Warnings) Restore( JsonElement raw, Session session, Func<ShapeDto, string, Shape> unpack )
    {
        var warnings = ImmutableArray.CreateBuilder<HistoryWarning>( );
        try
        {
            var dto = JsonSerializer.Deserialize( raw, SessionJson.Default.HistoryDto ) ?? throw new JsonException( );
            var verified = new Dictionary<string, Shape>( StringComparer.Ordinal );
            var invalid = new HashSet<string>( StringComparer.Ordinal );

            Shape Version( string hash )
            {
                if ( verified.TryGetValue( hash, out var known ) )
                {
                    return known;
                }

                if ( invalid.Contains( hash ) || !dto.ShapePool.TryGetValue( hash, out var value ) )
                {
                    throw new GeometryException( );
                }

                try
                {
                    var shape = JsonSerializer.Deserialize( value, SessionJson.Default.ShapeDto ) ?? throw new GeometryException( );
                    if ( WireHash.Of( JsonSerializer.SerializeToUtf8Bytes( shape, SessionJson.Default.ShapeDto ) ) != hash )
                    {
                        throw new GeometryException( );
                    }

                    var unpacked = unpack( shape, hash );
                    verified.Add( hash, unpacked );

                    return unpacked;
                }
                catch ( Exception error ) when ( BadHistory( error ) )
                {
                    invalid.Add( hash );

                    throw;
                }
            }

            var histories = session.Histories.ToBuilder( );
            foreach ( var scene in session.Document.AllScenes( ) )
            {
                if ( !dto.Scenes.TryGetValue( scene.Id.Value, out var history ) )
                {
                    continue;
                }

                if ( history is null )
                {
                    warnings.Add( new( scene.Id, "Invalid history record" ) );

                    continue;
                }

                var undo = Replay( scene, history.Undo, undo: true, Version, session.Document.Assets, warnings );
                var redo = Replay( scene, history.Redo, undo: false, Version, session.Document.Assets, warnings );

                histories[scene.Id] = new( undo, redo );
            }

            // Diagnose unused entries without discarding valid chains in other scenes.
            foreach ( var hash in dto.ShapePool.Keys )
            {
                if ( verified.ContainsKey( hash ) )
                {
                    continue;
                }

                if ( invalid.Contains( hash ) )
                {
                    warnings.Add( new( null, "Invalid history pool entry" ) );

                    continue;
                }

                try
                {
                    Version( hash );
                }
                catch ( Exception error ) when ( BadHistory( error ) )
                {
                    warnings.Add( new( null, "Invalid history pool entry" ) );
                }
            }

            return (session with { Histories = histories.ToImmutable( ) }, warnings.ToImmutable( ));
        }
        catch ( Exception error ) when ( BadHistory( error ) )
        {
            warnings.Add( new( null, "Invalid history pool" ) );

            return (session, warnings.ToImmutable( ));
        }
    }

    private static ImmutableArray<HistoryStep> Replay( Scene current, JsonElement[] elements, bool undo, Func<string, Shape> version,
        ImmutableDictionary<AssetId, AssetInfo> assets, ImmutableArray<HistoryWarning>.Builder warnings, int cap = DrawingDefaultLimits.MaximumUndoLimit )
    {
        var steps = new List<HistoryStep>( );
        var scratch = current;
        foreach ( var raw in elements
                     .TakeLast( cap )
                     .Reverse( ) )
        {
            try
            {
                var dto = JsonSerializer.Deserialize( raw, SessionJson.Default.StepDto ) ?? throw new JsonException( );
                var diff = ReadDiff( dto, scratch, version );
                var applied = (undo ? diff.Invert( ) : diff).Apply( scratch, Kinds );
                if ( !applied.Success || !Valid( applied.Value, assets ) )
                {
                    throw new GeometryException( );
                }

                var read = undo ? new HistoryStep( dto.Label, applied.Value, scratch ) : new HistoryStep( dto.Label, scratch, applied.Value );
                steps.Add( read with { At = Time( dto.At ), MarksStart = dto.MarksStart is true, MarksEnd = dto.MarksEnd is true } );
                scratch = applied.Value;
            }
            catch ( Exception error ) when ( BadHistory( error ) )
            {
                warnings.Add( new( current.Id, "History truncated at invalid step" ) );

                break;
            }
        }

        steps.Reverse( );

        return steps.ToImmutableArray( );
    }

    private static SceneDiff ReadDiff( StepDto step, Scene scene, Func<string, Shape> version )
    {
        var before = SceneMetadata.From( scene );
        var after = before;
        var adds = ImmutableArray.CreateBuilder<IndexedShape>( );
        var removes = ImmutableArray.CreateBuilder<IndexedShape>( );
        var replaces = ImmutableArray.CreateBuilder<ShapeReplacement>( );
        ImmutableArray<ShapeId> oldOrder = [], newOrder = [];
        var metadataSeen = false;
        var orderSeen = false;
        foreach ( var change in step.Changes )
        {
            switch ( change )
            {
                case AddDto add:
                    adds.Add( new( add.Index, version( add.After ) ) );

                    break;
                case RemoveDto remove:
                    removes.Add( new( remove.Index, version( remove.Before ) ) );

                    break;
                case ReplaceDto replace:
                    replaces.Add( new( version( replace.Before ), version( replace.After ) ) );

                    break;
                case OrderDto order when !orderSeen:
                    oldOrder = order
                        .BeforeIds.Select( id => new ShapeId( id ) )
                        .ToImmutableArray( );

                    newOrder = order
                        .AfterIds.Select( id => new ShapeId( id ) )
                        .ToImmutableArray( );

                    orderSeen = true;

                    break;
                case PageMetadataDto metadata
                    when !metadataSeen && metadata.Before.Board == scene.Board.Value && metadata.After.Board == scene.Board.Value:
                    before = Metadata( metadata.Before );
                    after = Metadata( metadata.After );
                    metadataSeen = true;

                    break;
                default:
                    throw new JsonException( );
            }
        }

        return new( before, after, adds.ToImmutable( ), removes.ToImmutable( ), replaces.ToImmutable( ), oldOrder,
            newOrder );
    }

    private static PageMetadataV2Dto Metadata( SceneMetadata value ) => new( value.Id.Value, value.Board.Value, value.Name,
        SessionCodec.Background( value.Background ), value.NextCallout, value.NextArrowLabel );

    /// <summary>Page metadata as schema 2 records it, each step on the page's own board.</summary>
    private static SceneMetadata Metadata( PageMetadataV2Dto value ) => new( new( value.Id ), new( value.Board ), value.Name,
        SessionCodec.Background( value.Background ), value.NextCallout, value.NextArrowLabel );

    private static bool Valid( Scene scene, ImmutableDictionary<AssetId, AssetInfo> assets ) =>
        DocumentValidator.ValidatePage( scene, assets, Kinds ).IsEmpty;

    private static bool BadHistory( Exception error ) =>
        error is GeometryException or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException;

    private sealed class VersionBudget( Dictionary<string, byte[]> geometryBytes )
    {
        private sealed record Entry( ShapeDto Shape, byte[] Bytes );

        private readonly Dictionary<string, Entry> _entries = new( StringComparer.Ordinal );

        private readonly Dictionary<string, int> _versions = new( StringComparer.Ordinal );

        private readonly Dictionary<string, int> _geometry = new( StringComparer.Ordinal );

        public long Bytes { get; private set; }

        public void Register( string hash, ShapeDto shape, byte[] bytes )
        {
            if ( _entries.TryGetValue( hash, out var entry ) &&
                 !entry
                     .Bytes.AsSpan( )
                     .SequenceEqual( bytes ) )
            {
                throw new GeometryException( );
            }

            _entries.TryAdd( hash, new( shape, bytes ) );
        }

        public void Retain( IEnumerable<string> hashes )
        {
            foreach ( var hash in hashes )
            {
                var count = _versions.GetValueOrDefault( hash );
                _versions[hash] = count + 1;
                if ( count > 0 )
                {
                    continue;
                }

                var entry = _entries[hash];
                Bytes += entry.Bytes.Length;
                var key = entry.Shape.Geometry;
                var geometryCount = _geometry.GetValueOrDefault( key );
                _geometry[key] = geometryCount + 1;
                if ( geometryCount == 0 )
                {
                    Bytes += geometryBytes[key].Length;
                }
            }
        }

        public void Release( IEnumerable<string> hashes )
        {
            foreach ( var hash in hashes )
            {
                if ( --_versions[hash] > 0 )
                {
                    continue;
                }

                var entry = _entries[hash];
                Bytes -= entry.Bytes.Length;
                if ( --_geometry[entry.Shape.Geometry] == 0 )
                {
                    Bytes -= geometryBytes[entry.Shape.Geometry].Length;
                }
            }
        }

        public Dictionary<string, byte[]> Pool( )
        {
            var pool = new Dictionary<string, byte[]>( StringComparer.Ordinal );
            foreach ( var (hash, entry) in _entries )
            {
                if ( _versions.GetValueOrDefault( hash ) > 0 )
                {
                    pool.Add( hash, entry.Bytes );
                }
            }

            return pool;
        }

        public HashSet<string> ReferencedGeometry( )
        {
            var used = new HashSet<string>( StringComparer.Ordinal );
            foreach ( var (key, count) in _geometry )
            {
                if ( count > 0 )
                {
                    used.Add( key );
                }
            }

            return used;
        }
    }
}
