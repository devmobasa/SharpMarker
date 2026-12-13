using System.Collections.Immutable;

namespace SharpMarker.Domain;

public enum ValidationCode
{
    InvalidArray, EmptyDocument, InvalidId, DuplicateSceneId, DuplicateShapeId, MissingActiveScene, OrphanGroup, MissingAsset,

    InvalidAsset, NonFinitePlacement, InvalidGeometry, InvalidCounter, InvalidName, InvalidStyle, InvalidBoard, DuplicateBoardId, MissingBoard,

    InvalidActivePage, PageLimit, InvalidOffset
}

public sealed record ValidationError( ValidationCode Code, SceneId? Scene = null, ShapeId? Shape = null );

/// <summary>
/// The rules a document keeps. A page alone is checked by <see cref="ValidatePage"/>; a document's pages, images and boards by
/// <see cref="Validate"/>, and a whole session, with where its pages were moved to, by <see cref="ValidateSession"/>.
/// <see cref="ValidateChange"/> checks a session against one that already passed, at the cost of what changed.
/// </summary>
public static class DocumentValidator
{
    /// <summary>The most live boards a document holds, whatever the configured limit for new ones.</summary>
    public const int BoardLimit = 99;

    public static ImmutableArray<ValidationError> ValidateSession( Session session, ShapeKindRegistry registry ) => ValidateSession( session, registry, null );

    /// <summary>
    /// Whether <paramref name="after"/> keeps <see cref="ValidateSession"/>'s rules, given that <paramref name="before"/> passed them. A page
    /// still held by reference was checked then and is skipped while every image it shows keeps its entry; a changed page has its own rules
    /// checked, but only the shapes it did not hold before are inspected, with any that show an image. Boards, membership and offsets are few
    /// and are checked whole. An invalid change is refused as <see cref="ValidateSession"/> refuses it, though perhaps with fewer errors.
    /// </summary>
    public static ImmutableArray<ValidationError> ValidateChange( Session before, Session after, ShapeKindRegistry registry ) =>
        ValidateSession( after, registry, before.Document );

    private static ImmutableArray<ValidationError> ValidateSession( Session session, ShapeKindRegistry registry, Document? before )
    {
        var errors = Validate( session.Document, registry, before );
        if ( !errors.IsEmpty )
        {
            return errors;
        }

        var kept = session
            .Document.AllScenes( )
            .Select( scene => scene.Id )
            .ToHashSet( );

        var offsets = session.PageOffsets.Where( pair => !kept.Contains( pair.Key ) || !Offset( pair.Value.X ) || !Offset( pair.Value.Y ) );

        return [.. offsets.Select( pair => new ValidationError( ValidationCode.InvalidOffset, pair.Key ) )];
    }

    private static bool Offset( float value ) => float.IsFinite( value ) && MathF.Abs( value ) <= Session.MaxPageOffset;

    /// <summary>The whole document: its pages and images, and its boards and which pages each holds.</summary>
    public static ImmutableArray<ValidationError> Validate( Document document, ShapeKindRegistry registry ) => Validate( document, registry, null );

    private static ImmutableArray<ValidationError> Validate( Document document, ShapeKindRegistry registry, Document? before )
    {
        var errors = ValidateScenes( document, registry, before )
            .ToBuilder( );

        if ( document.Boards.IsDefault )
        {
            errors.Add( new( ValidationCode.InvalidArray ) );
        }

        if ( errors.Any( error => error.Code == ValidationCode.InvalidArray ) )
        {
            return errors.ToImmutable( );
        }

        ValidateBoards( document, errors );
        ValidateMembership( document, errors );

        return errors.ToImmutable( );
    }

    private static ImmutableArray<ValidationError> ValidateScenes( Document document, ShapeKindRegistry registry, Document? before )
    {
        var errors = ImmutableArray.CreateBuilder<ValidationError>( );
        if ( document.Scenes.IsDefault ||
             document.DeletedScenes.IsDefault ||
             document.DeletedBoards.IsDefault ||
             document.DeletedBoards.Any( deleted => deleted is null || deleted.Pages.IsDefault ) )
        {
            errors.Add( new( ValidationCode.InvalidArray ) );

            return errors.ToImmutable( );
        }

        if ( document.Scenes.IsEmpty )
        {
            errors.Add( new( ValidationCode.EmptyDocument ) );
        }

        if ( !document.Scenes.Any( scene => scene.Id == document.ActiveScene ) )
        {
            errors.Add( new( ValidationCode.MissingActiveScene ) );
        }

        var checkedPages = CheckedPages( before );
        var ids = new HashSet<SceneId>( );
        foreach ( var scene in document.AllScenes( ) )
        {
            if ( !ids.Add( scene.Id ) )
            {
                errors.Add( new( ValidationCode.DuplicateSceneId, scene.Id ) );
            }

            var prior = Prior( checkedPages, scene, before, document, registry );
            if ( !ReferenceEquals( prior, scene ) )
            {
                ValidateScene( scene, prior, document.Assets, registry, errors );
            }
        }

        foreach ( var (id, info) in document.Assets )
        {
            if ( id.Sha256Hex is null || id != info.Id || info.Width <= 0 || info.Height <= 0 || info.Bytes < 0 || string.IsNullOrWhiteSpace( info.MediaType ) )
            {
                errors.Add( new( ValidationCode.InvalidAsset ) );
            }
        }

        return errors.ToImmutable( );
    }

    /// <summary>The pages of a document that already passed, by id; none when there is no such document.</summary>
    private static Dictionary<SceneId, Scene>? CheckedPages( Document? before )
    {
        if ( before is null )
        {
            return null;
        }

        var pages = new Dictionary<SceneId, Scene>( );
        foreach ( var scene in before.AllScenes( ) )
        {
            pages.TryAdd( scene.Id, scene );
        }

        return pages;
    }

    /// <summary>
    /// The checked page <paramref name="scene"/> replaces, when its checks still hold: none for a new page, or for one that shows an image
    /// whose entry the image table no longer keeps as it was.
    /// </summary>
    private static Scene? Prior( Dictionary<SceneId, Scene>? pages, Scene scene, Document? before, Document document, ShapeKindRegistry registry )
    {
        if ( pages is null || !pages.TryGetValue( scene.Id, out var prior ) )
        {
            return null;
        }

        return KeepsImages( prior, before!.Assets, document.Assets, registry ) ? prior : null;
    }

    private static bool KeepsImages( Scene scene, ImmutableDictionary<AssetId, AssetInfo> before, ImmutableDictionary<AssetId, AssetInfo> after,
        ShapeKindRegistry registry )
    {
        if ( ReferenceEquals( before, after ) )
        {
            return true;
        }

        foreach ( var id in registry.ImagesOf( scene ) )
        {
            if ( !before.TryGetValue( id, out var was ) || !after.TryGetValue( id, out var now ) || was != now )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Each board on its own: a valid id unique among live and deleted boards, a name, valid paper; at most <see cref="BoardLimit"/> live;
    /// and Overlay live and transparent.
    /// </summary>
    private static void ValidateBoards( Document document, ImmutableArray<ValidationError>.Builder errors )
    {
        var ids = new HashSet<BoardId>( );
        foreach ( var board in document.Boards.Concat( document.DeletedBoards.Select( deleted => deleted.Board ) ) )
        {
            if ( board is null || !board.Id.IsValid || board.Look is null || board.Look.Paper is not { IsValid: true } || board.Pen is null )
            {
                errors.Add( new( ValidationCode.InvalidBoard ) );

                continue;
            }

            if ( !ids.Add( board.Id ) )
            {
                errors.Add( new( ValidationCode.DuplicateBoardId ) );
            }

            if ( string.IsNullOrWhiteSpace( board.Name ) || board.Name.Length > DocumentNames.BoardNameCharacters )
            {
                errors.Add( new( ValidationCode.InvalidName ) );
            }
        }

        if ( document.Boards.Length > BoardLimit )
        {
            errors.Add( new( ValidationCode.InvalidBoard ) );
        }

        if ( document.FindBoard( BoardId.Overlay ) is not { Look.Color: null } )
        {
            errors.Add( new( ValidationCode.MissingBoard ) );
        }
    }

    /// <summary>
    /// Which pages each board holds: every live page is on a live board, Overlay always has one and holds no picture but a baked layer, each
    /// board's active page is one of its own, the shown page is its board's, and the live pages fit the limit.
    /// </summary>
    private static void ValidateMembership( Document document, ImmutableArray<ValidationError>.Builder errors )
    {
        if ( document.Scenes.Length - 1 > DocumentEdits.SceneLimit )
        {
            errors.Add( new( ValidationCode.PageLimit ) );
        }

        var live = document
            .Boards.Where( board => board is not null )
            .Select( board => board.Id )
            .ToHashSet( );

        foreach ( var page in document.Scenes.Where( page => !live.Contains( page.Board ) ) )
        {
            errors.Add( new( ValidationCode.MissingBoard, page.Id ) );
        }

        foreach ( var page in document
                     .PagesOf( BoardId.Overlay )
                     .Where( page => !DocumentEdits.Overlaid( page.Background ) ) )
        {
            errors.Add( new( ValidationCode.InvalidBoard, page.Id ) );
        }

        foreach ( var board in document.Boards.Where( board => board is not null ) )
        {
            var pages = document
                .PagesOf( board.Id )
                .Select( page => page.Id )
                .ToHashSet( );

            if ( board.ActivePage is { } active ? !pages.Contains( active ) : pages.Count > 0 || board.Id == BoardId.Overlay )
            {
                errors.Add( new( ValidationCode.InvalidActivePage, board.ActivePage ) );
            }
        }

        foreach ( var deleted in document.DeletedBoards.Where( deleted => deleted?.Board is not null ) )
        {
            var pages = deleted
                .Pages.Select( page => page.Id )
                .ToHashSet( );

            if ( deleted.Pages.Any( page => page.Board != deleted.Board.Id ) || deleted.Board.ActivePage is { } active && !pages.Contains( active ) )
            {
                errors.Add( new( ValidationCode.InvalidBoard ) );
            }
        }

        if ( document.Scenes.FirstOrDefault( scene => scene.Id == document.ActiveScene ) is { } shown &&
             document.FindBoard( shown.Board )
                 ?.ActivePage !=
             shown.Id )
        {
            errors.Add( new( ValidationCode.InvalidActivePage, shown.Id ) );
        }
    }

    /// <summary>
    /// One scene on its own, against the document's images: what an edit's result and a restored history step must satisfy. The
    /// document's own rules, such as unique scene ids and a valid image table, are <see cref="Validate"/>'s.
    /// </summary>
    public static ImmutableArray<ValidationError> ValidatePage( Scene scene, ImmutableDictionary<AssetId, AssetInfo> assets, ShapeKindRegistry registry ) =>
        ValidatePage( null, scene, assets, registry );

    /// <summary>
    /// <paramref name="after"/> as a page on its own, given that <paramref name="before"/>, the page it replaces, passed: the shapes it still
    /// holds are not inspected again, except those that show an image, since the image table may have changed since.
    /// </summary>
    public static ImmutableArray<ValidationError> ValidatePage( Scene? before, Scene after, ImmutableDictionary<AssetId, AssetInfo> assets,
        ShapeKindRegistry registry )
    {
        var errors = ImmutableArray.CreateBuilder<ValidationError>( );
        ValidateScene( after, before, assets, registry, errors );

        return errors.ToImmutable( );
    }

    private static void ValidateScene( Scene scene, Scene? prior, ImmutableDictionary<AssetId, AssetInfo> assets, ShapeKindRegistry registry,
        ImmutableArray<ValidationError>.Builder errors )
    {
        if ( scene.Id.Value == Guid.Empty || !scene.Board.IsValid )
        {
            errors.Add( new( ValidationCode.InvalidId, scene.Id ) );
        }

        if ( string.IsNullOrWhiteSpace( scene.Name ) || scene.Name.Length > DocumentNames.PageNameCharacters )
        {
            errors.Add( new( ValidationCode.InvalidName, scene.Id ) );
        }

        if ( scene is { NextCallout: < 1 } or { NextArrowLabel: < 1 } )
        {
            errors.Add( new( ValidationCode.InvalidCounter, scene.Id ) );
        }

        if ( scene.Background is ImageBackground image && (!assets.ContainsKey( image.Asset ) || !Enum.IsDefined( image.Fit )) )
        {
            errors.Add( new( ValidationCode.MissingAsset, scene.Id ) );
        }

        if ( scene.Background is ImageBackground positioned && (positioned.Frame is not { } frame || frame.IsEmpty || !Coordinate.Editable( frame )) )
        {
            errors.Add( new( ValidationCode.InvalidGeometry, scene.Id ) );
        }

        if ( scene.Background is null )
        {
            errors.Add( new( ValidationCode.InvalidGeometry, scene.Id ) );
        }

        if ( scene.Shapes.IsDefault )
        {
            errors.Add( new( ValidationCode.InvalidArray, scene.Id ) );

            return;
        }

        var held = new HeldShapes( prior, registry );
        var ids = new HashSet<ShapeId>( scene.Shapes.Length );
        var groups = new Dictionary<GroupId, int>( );
        for ( var index = 0; index < scene.Shapes.Length; index++ )
        {
            var shape = scene.Shapes[index];
            if ( shape is null )
            {
                errors.Add( new( ValidationCode.InvalidGeometry, scene.Id ) );

                continue;
            }

            if ( shape.Id.Value == Guid.Empty || shape.Group is { Value: var value } && value == Guid.Empty )
            {
                errors.Add( new( ValidationCode.InvalidId, scene.Id, shape.Id ) );
            }

            if ( !ids.Add( shape.Id ) )
            {
                errors.Add( new( ValidationCode.DuplicateShapeId, scene.Id, shape.Id ) );
            }

            if ( shape.Group is { } group )
            {
                groups[group] = groups.GetValueOrDefault( group ) + 1;
            }

            if ( !held.Covers( shape, index ) )
            {
                ValidateShape( shape, scene, assets, registry, errors );
            }
        }

        foreach ( var (_, count) in groups )
        {
            if ( count < 2 )
            {
                errors.Add( new( ValidationCode.OrphanGroup, scene.Id ) );
            }
        }
    }

    private static void ValidateShape( Shape shape, Scene scene, ImmutableDictionary<AssetId, AssetInfo> assets, ShapeKindRegistry registry,
        ImmutableArray<ValidationError>.Builder errors )
    {
        if ( !float.IsFinite( shape.Placement.Rotation ) || !Coordinate.Editable( shape.Placement.Origin ) )
        {
            errors.Add( new( ValidationCode.NonFinitePlacement, scene.Id, shape.Id ) );
        }

        if ( shape.Style is null || shape.Style.Width <= 0 || !Enum.IsDefined( shape.Style.Cap ) || !Enum.IsDefined( shape.Style.Join ) )
        {
            errors.Add( new( ValidationCode.InvalidStyle, scene.Id, shape.Id ) );
        }

        if ( !registry.TryFor( shape, out var kind ) )
        {
            errors.Add( new( ValidationCode.InvalidGeometry, scene.Id, shape.Id ) );

            return;
        }

        var inspection = kind!.Inspect( shape, assets );
        if ( !inspection.Valid )
        {
            errors.Add( new( ValidationCode.InvalidGeometry, scene.Id, shape.Id ) );
        }

        foreach ( var asset in inspection.Assets )
        {
            if ( !assets.ContainsKey( asset ) )
            {
                errors.Add( new( ValidationCode.MissingAsset, scene.Id, shape.Id ) );
            }
        }
    }

    /// <summary>
    /// The shapes a checked page held, found at the same place first and by reference otherwise, so a shape added at the end costs no lookup.
    /// A held shape that shows an image is not covered while the page showed one, since the image's entry may have changed.
    /// </summary>
    private struct HeldShapes
    {
        private readonly Scene? _prior;

        private readonly ShapeKindRegistry _registry;

        private readonly bool _showsImages;

        private HashSet<Shape>? _byReference;

        internal HeldShapes( Scene? prior, ShapeKindRegistry registry )
        {
            _prior = prior;
            _registry = registry;
            _showsImages = prior is not null && !registry.ImagesOf( prior ).IsEmpty;
        }

        internal bool Covers( Shape shape, int index )
        {
            if ( _prior is null || !IsHeld( _prior.Shapes, shape, index ) )
            {
                return false;
            }

            return !_showsImages || _registry.TryFor( shape, out var kind ) && kind!.Assets( shape ).IsEmpty;
        }

        private bool IsHeld( ImmutableArray<Shape> shapes, Shape shape, int index )
        {
            if ( index < shapes.Length && ReferenceEquals( shapes[index], shape ) )
            {
                return true;
            }

            _byReference ??= new( shapes, ReferenceEqualityComparer.Instance );

            return _byReference.Contains( shape );
        }
    }
}
