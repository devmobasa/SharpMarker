using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class DocumentContractTests
{
    [Fact]
    public void AnImageBackgroundWithoutItsDocumentFrameIsInvalid( )
    {
        var session = Session.Create( start: BoardId.Whiteboard );
        var id = new AssetId( new string( 'a', 64 ) );
        var document = session.Document with
        {
            Assets = session.Document.Assets.Add( id, new( id, "image/png", 200, 100, 100 ) ),
            Scenes = session.Document.Scenes.SetItem( 1, session.Document.Active with { Background = new ImageBackground( id ) } )
        };

        Assert.Contains( DocumentValidator.Validate( document, KindCatalog.Create( ) ), error => error.Code == ValidationCode.InvalidGeometry );
        document = document with
        {
            Scenes = document.Scenes.SetItem( 1, document.Active with { Background = new ImageBackground( id ) { Frame = new( 20, 30, 220, 130 ) } } )
        };

        Assert.Empty( DocumentValidator.Validate( document, KindCatalog.Create( ) ) );
    }

    [Fact]
    public void FreshSessionIsValidAndEverySceneStartsItsOwnCountersAndHistory( )
    {
        var session = Session.Create( );
        Assert.Empty( DocumentValidator.Validate( session.Document, KindCatalog.Create( ) ) );
        var scene = session.Document.Scenes.Single( );
        Assert.Equal( scene.Id, session.Document.ActiveScene );
        Assert.Equal( 1, scene.NextCallout );
        Assert.Equal( 1, scene.NextArrowLabel );
        Assert.Empty( session.Histories[scene.Id].Undo );
        Assert.Empty( session.Histories[scene.Id].Redo );
    }

    [Fact]
    public void ValidatorReportsDuplicateIdsOrphanGroupsMissingAssetsAndNonfinitePlacement( )
    {
        var session = Session.Create( );
        var scene = session.Document.Scenes[0];
        var shape = Box( ) with { Group = GroupId.New( ), Placement = new Placement( default, float.NaN ) };
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = shape.Style,
            Asset = new( new string( 'a', 64 ) ),
            Size = new( 10, 10 )
        };

        scene = scene with { Shapes = [shape, shape with { Group = null }, image] };
        var document = session.Document with { Scenes = [scene, scene], ActiveScene = SceneId.New( ) };
        var errors = DocumentValidator.Validate( document, KindCatalog.Create( ) );
        Assert.Contains( errors, error => error.Code == ValidationCode.DuplicateShapeId );
        Assert.Contains( errors, error => error.Code == ValidationCode.DuplicateSceneId );
        Assert.Contains( errors, error => error.Code == ValidationCode.OrphanGroup );
        Assert.Contains( errors, error => error.Code == ValidationCode.MissingAsset );
        Assert.Contains( errors, error => error.Code == ValidationCode.NonFinitePlacement );
        Assert.Contains( errors, error => error.Code == ValidationCode.MissingActiveScene );
    }

    /// <summary>A page is checked on its own against the document's images; the document's own rules are not its.</summary>
    [Fact]
    public void APageIsValidatedOnItsOwnAgainstTheDocumentsImages( )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Box( )
                .Style,
            Asset = asset,
            Size = new( 10, 10 )
        };

        var page = Scene.Create( "Page" ) with { Shapes = [image] };
        var nameless = page with { Name = "" };
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( asset, new( asset, "image/png", 10, 10, 100 ) );

        Assert.Contains( DocumentValidator.ValidatePage( page, ImmutableDictionary<AssetId, AssetInfo>.Empty, KindCatalog.Create( ) ),
            error => error.Code == ValidationCode.MissingAsset );

        Assert.Empty( DocumentValidator.ValidatePage( page, assets, KindCatalog.Create( ) ) );
        Assert.Contains( DocumentValidator.ValidatePage( nameless, assets, KindCatalog.Create( ) ), error => error.Code == ValidationCode.InvalidName );
    }

    [Fact]
    public void AllScenesListsTheLivePagesThenTheDeletedOnesThenThoseOfDeletedBoards( )
    {
        var first = Scene.Create( "First" );
        var second = Scene.Create( "Second" );
        var deleted = Scene.Create( "Deleted" );
        var kept = Scene.Create( "Kept", board: new( "cork" ) );
        var cork = new DeletedBoard( new( new( "cork" ), "Cork", BoardLook.Transparent, kept.Id, BoardPen.Keep, false ), 3, [kept], DateTimeOffset.UnixEpoch );
        var document = new Document( BoardTemplates.BuiltIns, [first, second], first.Id, [new( deleted, 1, DateTimeOffset.UnixEpoch )], [cork],
            ImmutableDictionary<AssetId, AssetInfo>.Empty );

        Assert.Equal( [first, second, deleted, kept], document.AllScenes( ) );
    }

    /// <summary>
    /// Arrow labels and callout numbers may both restart at 1, as Wayscriber's "Reset numbering to 1" does, so a counter can sit below
    /// numbers already drawn; a counter below 1 is still invalid, in deleted scenes too.
    /// </summary>
    [Fact]
    public void ValidatorChecksDeletedScenesAndAllowsExplicitArrowAndCalloutRestarts( )
    {
        var session = Session.Create( );
        var scene = session.Document.Scenes[0];
        var style = Box( ).Style;

        scene = scene with
        {
            Shapes =
            [
                new ArrowShape
                {
                    Id = ShapeId.New( ),
                    Placement = default,
                    Style = style,
                    Label = 10
                },
                new CalloutShape
                {
                    Id = ShapeId.New( ),
                    Placement = default,
                    Style = style,
                    Number = 3
                }
            ],
            NextArrowLabel = 1,
            NextCallout = 1
        };

        Assert.Empty( DocumentValidator.Validate( session.Document with { Scenes = [scene] }, KindCatalog.Create( ) ) );
        var deleted = Scene.Create( "Deleted" ) with { NextCallout = 0 };
        var errors = DocumentValidator.Validate( session.Document with { DeletedScenes = [new( deleted, 0, DateTimeOffset.UnixEpoch )] },
            KindCatalog.Create( ) );

        Assert.Contains( errors, error => error.Code == ValidationCode.InvalidCounter );
        Assert.Contains( DocumentValidator.Validate( session.Document with { Scenes = default }, KindCatalog.Create( ) ),
            error => error.Code == ValidationCode.InvalidArray );
    }

    [Fact]
    public void IndexReusesBackingArrayAndExpandsGroupsInDrawOrder( )
    {
        var group = GroupId.New( );
        var a = Box( ) with { Group = group };
        var b = Box( ) with { Group = group };
        var c = Box( );
        var scene = Scene.Create( "Scene" ) with { Shapes = [a, b, c] };
        var index = SceneIndex.For( scene );
        Assert.Same( index, SceneIndex.For( scene with { Name = "Renamed" }, index ) );
        Assert.Equal( new[] { a.Id, b.Id }, index.ExpandGroups( [b.Id] ) );
        Assert.NotSame( index, SceneIndex.For( scene with { Shapes = scene.Shapes.SetItem( 0, a with { Locked = true } ) }, index ) );
        Assert.True( index.TryGet( c.Id, out var found ) );
        Assert.Same( c, found );
    }

    internal static RectangleShape Box( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = ToolSettings
            .Create( )
            .StyleFor( Tool.Rectangle ),
        Size = new( 10, 10 )
    };

    [Fact]
    public void ImageCropUsesAssetPixelsInsteadOfLogicalDisplaySize( )
    {
        var session = Session.Create( );
        var asset = new AssetId( new string( 'a', 64 ) );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Box( )
                .Style,
            Asset = asset,
            Size = new Size2( 320, 180 ),
            Crop = new Rect2( 0, 0, 3840, 2160 )
        };

        var scene = session.Document.Scenes[0] with { Shapes = [shape] };
        var document = session.Document with { Scenes = [scene], Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 3840, 2160, 100 ) ) };
        Assert.Empty( DocumentValidator.Validate( document, KindCatalog.Create( ) ) );
        var bad = shape with { Crop = new Rect2( 0, 0, 3841, 2160 ) };
        Assert.Contains( DocumentValidator.Validate( document with { Scenes = [scene with { Shapes = [bad] }] }, KindCatalog.Create( ) ),
            error => error.Code == ValidationCode.InvalidGeometry );
    }
}
