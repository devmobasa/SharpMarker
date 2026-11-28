using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>Image-scene publication and unique encoded-asset budgets, independent of files and pixels.</summary>
public static class ImageSceneEdits
{
    private const int MostBoardNameCharacters = 64;

    public const int MaximumRetainedAssets = 256;

    public const long LiveBytes = 128L * 1024 * 1024;

    public const long RetainedBytes = 256L * 1024 * 1024;

    public static EditResult<Session> Import( Session session, AssetInfo asset, string name, ShapeKindRegistry kinds, Rect2? view = null,
        int limit = BoardEdits.DefaultLimit )
    {
        if ( DocumentEdits.Full( session.Document ) )
        {
            return new( session, EditRefusal.SceneLimit );
        }

        if ( asset.Id.Sha256Hex is null ||
             asset.MediaType is not (ProtocolNames.ImagePng or ProtocolNames.ImageJpeg) ||
             asset.Width is <= 0 or > 16384 ||
             asset.Height is <= 0 or > 16384 ||
             ( long ) asset.Width * asset.Height > 16_000_000 ||
             asset.Bytes is <= 0 or > 32 * 1024 * 1024 ||
             string.IsNullOrWhiteSpace( name ) ||
             session.Document.Assets.TryGetValue( asset.Id, out var existing ) && existing != asset )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        var bounds = view ?? new Rect2( 0, 0, asset.Width, asset.Height );
        if ( bounds.IsEmpty || !Coordinate.Editable( bounds ) )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        var frame = Fitted( asset, bounds );

        // A picture page goes on the shown board, after the shown page; never on Overlay, whose pages are over the live desktop.
        var shown = session.Document.ActiveBoard.Id;
        var board = shown == BoardId.Overlay ? BoardId.Whiteboard : shown;
        var made = BoardEdits.WithBuiltIn( session, board, limit );
        if ( !made.Success )
        {
            return new( session, made.Refusal );
        }

        var working = made.Value;
        var document = working.Document;
        var scene = Scene.Create( UniqueName( session, name ), new ImageBackground( asset.Id ) { Frame = frame }, board );
        var after = board == shown
            ? document.Active
            : document
                .PagesOf( board )
                .LastOrDefault( );

        var index = after is null ? document.Scenes.Length : document.Scenes.IndexOf( after ) + 1;
        var candidate = working with
        {
            Document =
            (document with { Scenes = document.Scenes.Insert( index, scene ), Assets = document.Assets.SetItem( asset.Id, asset ) }).Activate( scene.Id ),
            Histories = working.Histories.Add( scene.Id, SceneHistory.Empty )
        };

        if ( BudgetRefusal( candidate, kinds ) is { } refusal )
        {
            return new( session, refusal );
        }

        return new( candidate );
    }

    private static Rect2 Fitted( AssetInfo asset, Rect2 bounds )
    {
        var ratio = MathF.Min( bounds.Width / asset.Width, bounds.Height / asset.Height );
        var width = asset.Width * ratio;
        var height = asset.Height * ratio;
        var left = bounds.Left + (bounds.Width - width) / 2;
        var top = bounds.Top + (bounds.Height - height) / 2;

        return new( left, top, left + width, top + height );
    }

    /// <summary>
    /// A new board of picture pages, opened on its first page. Pages join in order until the page limit or an image budget would pass, and the rest are left
    /// out; refused when not even the first fits, so nothing half made stays.
    /// </summary>
    public static EditResult<Session> ImportBoard( Session session, string name, IReadOnlyList<AssetInfo> pages, ShapeKindRegistry kinds, Rect2 view,
        int limit = BoardEdits.DefaultLimit )
    {
        var board = new Board( BoardEdits.NewId( session.Document ), BoardName( name ), BoardLook.Solid( new( 255, 255, 255 ) ), null, BoardPen.Keep, false );
        var made = BoardEdits.Create( session, board, limit, atEnd: true );
        if ( !made.Success )
        {
            return made;
        }

        var id = made.Value.Document.Boards[^1].Id;
        var working = made.Value;
        var first = default( SceneId? );
        foreach ( var asset in pages )
        {
            if ( AddPage( working, id, asset, kinds, view ) is not { } next )
            {
                break;
            }

            first ??= next.Document.Scenes[^1].Id;
            working = next;
        }

        if ( first is not { } opened )
        {
            return new( session, EditRefusal.AssetBudget );
        }

        return new( working with { Document = working.Document.Activate( opened ) } );
    }

    /// <summary>A file's name as a board may hold it: trimmed to the limit, and never empty or cut through a character.</summary>
    private static string BoardName( string name )
    {
        var trimmed = name.Trim( );
        if ( trimmed.Length == 0 )
        {
            return LocalNames.PdfBoard;
        }

        var length = Math.Min( trimmed.Length, MostBoardNameCharacters );
        if ( length < trimmed.Length && char.IsHighSurrogate( trimmed[length - 1] ) )
        {
            length--;
        }

        return trimmed[..length].TrimEnd( );
    }

    private static Session? AddPage( Session session, BoardId board, AssetInfo asset, ShapeKindRegistry kinds, Rect2 view )
    {
        var document = session.Document;
        if ( DocumentEdits.Full( document ) )
        {
            return null;
        }

        var number = document
            .PagesOf( board )
            .Count( ) +
                     1;

        var page = Scene.Create( LocalNames.Page + " " + number, new ImageBackground( asset.Id ) { Frame = Fitted( asset, view ) }, board );
        var candidate = session with
        {
            Document = document with { Scenes = document.Scenes.Add( page ), Assets = document.Assets.SetItem( asset.Id, asset ) },
            Histories = session.Histories.Add( page.Id, SceneHistory.Empty )
        };

        return BudgetRefusal( candidate, kinds ) is null ? candidate : null;
    }

    private static string UniqueName( Session session, string name )
    {
        name = name.Trim( );
        name = name[..Math.Min( 64, name.Length )];
        var names = session
            .Document.Scenes.Select( scene => scene.Name )
            .ToHashSet( StringComparer.Ordinal );

        var next = name;
        for ( var number = 2; names.Contains( next ); number++ )
        {
            var suffix = " (" + number + ")";
            next = name[..Math.Min( name.Length, 64 - suffix.Length )] + suffix;
        }

        return next;
    }

    public static long AvailableBytes( Session session, ShapeKindRegistry kinds ) => Math.Max( 0,
        LiveBytes - CountBytes( Assets( session.Document.Scenes, kinds ), session.Document.Assets, LiveBytes ) );

    public static bool WithinBudget( Session session, ShapeKindRegistry kinds ) => BudgetRefusal( session, kinds ) is null;

    public static EditRefusal? BudgetRefusal( Session session, ShapeKindRegistry kinds ) =>
        LiveRefusal( session, kinds ) ?? HeldRefusal( session, ReferencedAssets( session, kinds ) );

    /// <summary>
    /// <see cref="BudgetRefusal(Session, ShapeKindRegistry)"/> for a session whose held images, as <see cref="ReferencedAssets"/> finds them, are
    /// known already, so a save that needs them anyway walks the session once.
    /// </summary>
    public static EditRefusal? BudgetRefusal( Session session, IReadOnlySet<AssetId> held, ShapeKindRegistry kinds ) =>
        LiveRefusal( session, kinds ) ?? HeldRefusal( session, held );

    private static EditRefusal? LiveRefusal( Session session, ShapeKindRegistry kinds ) =>
        CountBytes( Assets( session.Document.Scenes, kinds ), session.Document.Assets, LiveBytes ) > LiveBytes ? EditRefusal.AssetBudget : null;

    /// <summary>The shared count and byte budgets for every image the session holds, its pages' and its history's.</summary>
    private static EditRefusal? HeldRefusal( Session session, IReadOnlySet<AssetId> held )
    {
        if ( held.Count > MaximumRetainedAssets )
        {
            return EditRefusal.AssetLimit;
        }

        return CountBytes( held, session.Document.Assets, RetainedBytes ) <= RetainedBytes ? null : EditRefusal.AssetBudget;
    }

    /// <summary>
    /// <see cref="BudgetRefusal(Session, ShapeKindRegistry)"/> for a replay that shows <paramref name="replayed"/> in place of
    /// <paramref name="shown"/>, refused only when <paramref name="before"/> kept the budget. Undo and redo move one step between the stacks,
    /// so the images the session holds stay the same; only the live budget can pass, and only when the page brings back an image it does not
    /// show now.
    /// </summary>
    internal static EditRefusal? ReplayRefusal( Session before, Session after, Scene shown, Scene replayed, ShapeKindRegistry kinds )
    {
        if ( !BringsBackImages( shown, replayed, kinds ) )
        {
            return null;
        }

        if ( LiveRefusal( after, kinds ) is null )
        {
            return null;
        }

        return WithinBudget( before, kinds ) ? EditRefusal.AssetBudget : null;
    }

    private static bool BringsBackImages( Scene shown, Scene replayed, ShapeKindRegistry kinds )
    {
        var showing = kinds.ImagesOf( shown );
        foreach ( var id in kinds.ImagesOf( replayed ) )
        {
            if ( !showing.Contains( id ) )
            {
                return true;
            }
        }

        return false;
    }

    public static HashSet<AssetId> ReferencedAssets( Session session, ShapeKindRegistry kinds ) => Assets( session
        .Document.AllScenes( )
        .Concat( session
            .Histories.Values.SelectMany( history => history.Undo.Concat( history.Redo ) )
            .SelectMany( step => new[] { step.Before, step.After } ) ), kinds );

    /// <summary>The images the pages show, each page's found once by the registry, without validating a shape.</summary>
    private static HashSet<AssetId> Assets( IEnumerable<Scene> scenes, ShapeKindRegistry kinds )
    {
        var ids = new HashSet<AssetId>( );
        foreach ( var scene in scenes )
        {
            foreach ( var id in kinds.ImagesOf( scene ) )
            {
                ids.Add( id );
            }
        }

        return ids;
    }

    private static long CountBytes( IEnumerable<AssetId> ids, IReadOnlyDictionary<AssetId, AssetInfo> assets, long limit )
    {
        var total = 0L;
        foreach ( var id in ids )
        {
            if ( !assets.TryGetValue( id, out var asset ) || asset.Bytes < 0 || asset.Bytes > limit - total )
            {
                return limit + 1;
            }

            total += asset.Bytes;
        }

        return total;
    }
}

file static class LocalNames
{
    internal const string Page = "Page";

    internal const string PdfBoard = "PDF";
}
