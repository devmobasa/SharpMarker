using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

/// <summary>A publication is checked against the session that already passed, at the cost of what it changed.</summary>
public sealed class ValidationScaleTests
{
    [Fact]
    public void AChangeIsInspectedOnlyWhereItAddsShapes( )
    {
        var counting = new CountingKinds( );
        var before = LargeSessions.Build( counting.Registry, pages: 4, shapes: 2_000, steps: 3 );
        var page = before.Document.Scenes[1];
        var after = Replace( before, page with { Shapes = page.Shapes.Add( LargeSessions.Stroke( 9_000 ) ) } );

        counting.Reset( );
        Assert.Empty( DocumentValidator.ValidateChange( before, after, counting.Registry ) );
        Assert.Equal( 1, counting.Inspections );

        counting.Reset( );
        Assert.Empty( DocumentValidator.ValidateSession( after, counting.Registry ) );
        Assert.True( counting.Inspections > 8_000, $"{counting.Inspections} inspections for a whole session" );
    }

    [Theory]
    [InlineData( "invalid-added" )]
    [InlineData( "invalid-inserted" )]
    [InlineData( "held-twice" )]
    [InlineData( "new-page" )]
    [InlineData( "image-entry-changed" )]
    [InlineData( "image-entry-removed" )]
    [InlineData( "deleted-page" )]
    public void AChangeIsRefusedWhereverAWholeCheckRefusesIt( string change )
    {
        var kinds = new CountingKinds( ).Registry;
        var built = LargeSessions.Build( kinds, pages: 3, shapes: 20, steps: 2, images: true );
        var before = change == "image-entry-changed" ? WithCroppedImage( built, built.Document.Scenes[1], 10 ) : built;
        Assert.Empty( DocumentValidator.ValidateSession( before, kinds ) );

        var after = Changed( before, change );

        Assert.NotEmpty( DocumentValidator.ValidateSession( after, kinds ) );
        Assert.NotEmpty( DocumentValidator.ValidateChange( before, after, kinds ) );
    }

    [Fact]
    public void AnUnchangedLargePageCostsNoAllocationPerShape( )
    {
        var small = Measure( 10 );
        var large = Measure( 10_000 );

        Assert.True( large <= small + 16_384, $"{small} bytes beside a 10-shape page, {large} beside a 10,000-shape page" );
    }

    private static long Measure( int shapes )
    {
        var kinds = new CountingKinds( ).Registry;
        var before = Session
            .Create( )
            .WithPages( [LargeSessions.Page( "Large", shapes ), LargeSessions.Page( "Drawn", 5 )] );

        var page = before.Document.Scenes[1];
        var after = Replace( before, page with { Shapes = page.Shapes.Add( LargeSessions.Stroke( 99 ) ) } );
        Assert.Empty( DocumentValidator.ValidateChange( before, after, kinds ) );

        var allocated = GC.GetAllocatedBytesForCurrentThread( );
        Assert.Empty( DocumentValidator.ValidateChange( before, after, kinds ) );

        return GC.GetAllocatedBytesForCurrentThread( ) - allocated;
    }

    private static Session Changed( Session before, string change )
    {
        var document = before.Document;
        var page = document.Scenes[1];
        var invalid = LargeSessions.Stroke( 5_000 ) with { Points = [new( 2e9f, 0 ), new( 1, 1 )] };

        return change switch
        {
            "invalid-added" => Replace( before, page with { Shapes = page.Shapes.Add( invalid ) } ),
            "invalid-inserted" => Replace( before, page with { Shapes = page.Shapes.Insert( 0, invalid ) } ),
            "held-twice" => Replace( before, page with { Shapes = page.Shapes.Add( page.Shapes[3] ) } ),
            "new-page" => before.WithPages( [.. document.Scenes, Scene.Create( "New", board: BoardId.Whiteboard ) with { Shapes = [invalid] }],
                document.ActiveScene ),
            "image-entry-changed" => before with
            {
                Document = document with { Assets = document.Assets.SetItem( LargeSessions.Asset( 1 ).Id, LargeSessions.Asset( 1 ) with { Width = 4 } ) }
            },
            "image-entry-removed" => before with { Document = document with { Assets = document.Assets.Remove( LargeSessions.Asset( 2 ).Id ) } },
            _ => before with
            {
                Document = document with
                {
                    DeletedScenes = [new( Scene.Create( "Gone", board: BoardId.Whiteboard ) with { Shapes = [invalid] }, 0, DateTimeOffset.UnixEpoch )]
                }
            }
        };
    }

    /// <summary>The page's image object cropped to <paramref name="width"/> pixels of its image, which a narrower entry no longer holds.</summary>
    private static Session WithCroppedImage( Session session, Scene page, float width )
    {
        var image = page.Shapes.OfType<ImageShape>( ).Single( );
        var cropped = page with { Shapes = page.Shapes.Replace( image, image with { Crop = new Rect2( 0, 0, width, 10 ) } ) };

        return Replace( session, cropped );
    }

    private static Session Replace( Session session, Scene page ) => session with
    {
        Document = session.Document with { Scenes = session.Document.Scenes.Replace( session.Document.Scenes.Single( item => item.Id == page.Id ), page ) }
    };
}
