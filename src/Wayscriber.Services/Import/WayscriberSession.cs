using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;

namespace Wayscriber.Services.Import;

internal sealed record ImportedWork( Session Session, Dictionary<AssetId, byte[]> Images, ImmutableArray<ImportEntry> Entries, int Shapes );

/// <summary>One-way decoding of Rust's externally tagged shape JSON; no source files are changed.</summary>
internal sealed partial class WayscriberSession
{
    private const int CurrentVersion = 8;

    private const int MaximumPages = 1000;

    private const int MaximumShapes = 100_000;

    private const int BoardIdDigestCharacters = 16;

    private const string ImportedPrefix = "Wayscriber ";

    private readonly Dictionary<AssetId, byte[]> _images = new( );

    private readonly ImmutableDictionary<AssetId, AssetInfo>.Builder _assets = ImmutableDictionary.CreateBuilder<AssetId, AssetInfo>( );

    private readonly ImmutableArray<ImportEntry>.Builder _entries = ImmutableArray.CreateBuilder<ImportEntry>( );

    private readonly ShapeKindRegistry _kinds = KindCatalog.Create( );

    private readonly ImmutableDictionary<SceneId, Vector2>.Builder _offsets = ImmutableDictionary.CreateBuilder<SceneId, Vector2>( );

    private int _shapeCount;

    private int _visitedShapes;

    internal static ImportedWork Read( byte[] bytes, string name ) => new WayscriberSession( ).Decode( bytes, name );

    private ImportedWork Decode( byte[] bytes, string name )
    {
        using var json = JsonDocument.Parse( bytes );
        var root = json.RootElement;
        var version = root.TryGetProperty( "version", out var number ) ? number.GetInt32( ) : 1;
        if ( version is < 1 or > CurrentVersion || root.ValueKind != JsonValueKind.Object )
        {
            throw new FormatException( );
        }

        var session = Session.Create( name );
        var boards = session.Document.Boards.ToBuilder( );
        var pages = session.Document.Scenes.ToBuilder( );
        var requested = Word( root, "active_board_id", Word( root, "active_mode" ) );
        SceneId? firstImported = null;
        SceneId? shown = null;
        foreach ( var (id, frames, appearance, active) in Boards( root ) )
        {
            if ( boards.Count >= BoardsConfig.LargestMaxCount || pages.Count >= MaximumPages )
            {
                throw new FormatException( );
            }

            var boardId = new BoardId( "import-" + Guid.NewGuid( ).ToString( global::Wayscriber.Config.GuidFormats.Compact )[..BoardIdDigestCharacters] );
            var look = Look( id, appearance );
            var boardPages = ReadPages( frames, boardId, look );
            var activePage = boardPages[Math.Clamp( active, 0, boardPages.Length - 1 )].Id;
            firstImported ??= activePage;
            if ( id == requested )
            {
                shown = activePage;
            }

            boards.Add( new( boardId, ImportedPrefix + id, look, activePage, Pen( appearance ), false ) );
            pages.AddRange( boardPages );
        }

        session = session with
        {
            Document = session.Document with
            {
                Boards = boards.ToImmutable( ),
                Scenes = pages.ToImmutable( ),
                Assets = _assets.ToImmutable( ),
                ActiveScene = shown ?? firstImported ?? session.Document.ActiveScene
            },
            PageOffsets = _offsets.ToImmutable( )
        };

        if ( root.TryGetProperty( "tool_state", out var tools ) && tools.ValueKind != JsonValueKind.Null )
        {
            _entries.Add( new( "tool_state", null, ImportDisposition.Skipped ) );
        }

        if ( !DocumentValidator.ValidateSession( session, _kinds ).IsEmpty )
        {
            throw new FormatException( );
        }

        return new( session, _images, _entries.ToImmutable( ), _shapeCount );
    }

    private ImmutableArray<Scene> ReadPages( IEnumerable<JsonElement> frames, BoardId board, BoardLook look )
    {
        var pages = ImmutableArray.CreateBuilder<Scene>( );
        foreach ( var frame in frames )
        {
            if ( pages.Count >= MaximumPages )
            {
                throw new FormatException( );
            }

            var page = Scene.Create( Word( frame, "page_name", (pages.Count + 1).ToString( CultureInfo.InvariantCulture ) ), board: board );
            var shapes = ImmutableArray.CreateBuilder<Shape>( );
            var highestCallout = 0;
            var highestArrowLabel = 0;
            foreach ( var drawn in frame.GetProperty( "shapes" ).EnumerateArray( ) )
            {
                if ( ++_visitedShapes > MaximumShapes )
                {
                    throw new FormatException( );
                }

                if ( ReadShape( drawn, look ) is { } imported )
                {
                    shapes.Add( imported.Shape );
                    _shapeCount++;
                    if ( imported.Inspection.CalloutNumber is { } callout )
                    {
                        highestCallout = Math.Max( highestCallout, callout );
                    }

                    if ( imported.Inspection.ArrowLabel is { } label )
                    {
                        highestArrowLabel = Math.Max( highestArrowLabel, label );
                    }
                }
            }

            pages.Add( page with
            {
                Shapes = shapes.ToImmutable( ),
                NextCallout = NextCounter( highestCallout ),
                NextArrowLabel = NextCounter( highestArrowLabel )
            } );

            if ( frame.TryGetProperty( "view_offset", out var offset ) )
            {
                var point = TuplePoint( offset, 2 );
                _offsets[page.Id] = new( point.X, point.Y );
            }

            if ( frame.TryGetProperty( "undo_stack", out var undo ) && undo.GetArrayLength( ) > 0 ||
                 frame.TryGetProperty( "redo_stack", out var redo ) && redo.GetArrayLength( ) > 0 )
            {
                _entries.Add( new( "history", null, ImportDisposition.Skipped ) );
            }
        }

        if ( pages.Count == 0 )
        {
            pages.Add( Scene.Create( "1", board: board ) );
        }

        return pages.ToImmutable( );
    }

    private (Shape Shape, ShapeInspection Inspection)? ReadShape( JsonElement drawn, BoardLook look )
    {
        var kind = "shape";
        try
        {
            var tagged = drawn.TryGetProperty( "shape", out var wrapped ) ? wrapped : drawn;
            if ( tagged.EnumerateObject( ).Count( ) != 1 )
            {
                throw new FormatException( );
            }

            var entry = tagged.EnumerateObject( ).Single( );
            kind = entry.Name;
            var shape = ConvertShape( kind, entry.Value, look );
            if ( shape is null )
            {
                _entries.Add( new( kind, null, ImportDisposition.Skipped ) );

                return null;
            }

            shape = shape with { Locked = Flag( drawn, "locked" ) };
            var assets = _assets.ToImmutable( );
            var page = Scene.Create( nameof( Shape ) ) with { Shapes = [shape] };
            if ( !DocumentValidator.ValidatePage( page, assets, _kinds ).IsEmpty )
            {
                throw new FormatException( );
            }

            var inspection = _kinds
                .For( shape )
                .Inspect( shape, assets );

            return (shape, inspection);
        }
        catch ( Exception error ) when ( error is JsonException or FormatException or ArgumentException or InvalidOperationException or
                                        KeyNotFoundException or OverflowException )
        {
            _entries.Add( new( kind, null, ImportDisposition.Invalid ) );

            return null;
        }
    }

    private static int NextCounter( int highest )
    {
        if ( highest < 1 )
        {
            return 1;
        }

        if ( highest == int.MaxValue )
        {
            return int.MaxValue;
        }

        return highest + 1;
    }

    private static IEnumerable<(string Id, IEnumerable<JsonElement> Frames, JsonElement Appearance, int Active)> Boards( JsonElement root )
    {
        if ( root.TryGetProperty( "boards", out var boards ) && boards.GetArrayLength( ) > 0 )
        {
            foreach ( var board in boards.EnumerateArray( ) )
            {
                board.TryGetProperty( "appearance", out var appearance );

                var active = board.TryGetProperty( "active_page", out var page ) ? page.GetInt32( ) : 0;

                yield return (board.GetProperty( "id" ).GetString( )!, board.GetProperty( "pages" ).EnumerateArray( ), appearance, active);
            }

            yield break;
        }

        foreach ( var id in new[] { "transparent", "whiteboard", "blackboard" } )
        {
            if ( root.TryGetProperty( id + "_pages", out var pages ) && pages.ValueKind == JsonValueKind.Array )
            {
                var active = root.TryGetProperty( id + "_active_page", out var page ) ? page.GetInt32( ) : 0;

                yield return (id, pages.EnumerateArray( ), default, active);
            }
            else if ( root.TryGetProperty( id, out var frame ) && frame.ValueKind == JsonValueKind.Object )
            {
                yield return (id, new[] { frame }, default, 0);
            }
        }
    }

    private static BoardLook Look( string id, JsonElement appearance )
    {
        var look = id switch
        {
            "whiteboard" => BoardTemplates.Whiteboard.Look,
            "blackboard" => BoardTemplates.Blackboard.Look,
            _ => BoardLook.Transparent
        };

        if ( appearance.ValueKind != JsonValueKind.Object )
        {
            return look;
        }

        if ( appearance.TryGetProperty( "background", out var color ) )
        {
            look = color.ValueKind == JsonValueKind.Object ? BoardLook.Solid( Color( color ) ) : BoardLook.Transparent;
        }

        if ( appearance.TryGetProperty( "grid", out var grid ) )
        {
            var kind = Word( grid, "kind" ) switch
            {
                "cartesian" => PaperKind.Grid,
                "isometric" => PaperKind.IsometricLines,
                "isometric-dots" => PaperKind.IsometricDots,
                _ => PaperKind.Plain
            };

            look = look with { Paper = new( kind, ( int ) Number( grid, "spacing", Paper.DefaultSpacing ) ) };
        }

        return look;
    }

    private static BoardPen Pen( JsonElement appearance )
    {
        if ( appearance.ValueKind != JsonValueKind.Object )
        {
            return BoardPen.Keep;
        }

        Rgba? color = null;
        if ( appearance.TryGetProperty( "default_pen_color", out var pen ) && pen.ValueKind == JsonValueKind.Object )
        {
            color = Color( pen );
        }

        return new( color, Flag( appearance, "auto_adjust_pen" ) );
    }

    private static float Number( JsonElement value, string key, float fallback = 0 ) =>
        value.TryGetProperty( key, out var field ) ? field.GetSingle( ) : fallback;

    private static bool Flag( JsonElement value, string key, bool fallback = false ) =>
        value.TryGetProperty( key, out var field ) ? field.GetBoolean( ) : fallback;

    private static string Word( JsonElement value, string key, string fallback = "" )
    {
        if ( value.TryGetProperty( key, out var field ) && field.ValueKind == JsonValueKind.String )
        {
            return field.GetString( )!;
        }

        return fallback;
    }

    private static Point2 Point( JsonElement value, string x, string y ) => new( Number( value, x ), Number( value, y ) );

    private static Size2 Size( JsonElement value ) => new( Number( value, "w" ), Number( value, "h" ) );

    private static Rgba Color( JsonElement value ) => new( Channel( value, "r" ), Channel( value, "g" ), Channel( value, "b" ), Channel( value, "a", 1 ) );

    private static byte Channel( JsonElement value, string key, float fallback = 0 )
    {
        var channel = Number( value, key, fallback );
        if ( channel is < 0 or > 1 )
        {
            throw new FormatException( );
        }

        return checked(( byte ) MathF.Round( channel * byte.MaxValue, MidpointRounding.AwayFromZero ));
    }
}
