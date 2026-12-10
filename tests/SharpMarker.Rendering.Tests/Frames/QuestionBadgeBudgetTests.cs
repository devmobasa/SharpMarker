using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class QuestionBadgeBudgetTests
{
    [Fact]
    public void StableLayoutAndPaintingAddNoManagedAllocations( )
    {
        var size = new SKSizeI( 800, 600 );
        var style = Session.Create( ).Tools.StyleFor( Tool.Rectangle );
        var shape = new RectangleShape { Id = ShapeId.New( ), Placement = new( new( 260, 210 ), 0 ), Size = new( 100, 60 ), Style = style };
        using var bitmap = new SKBitmap( size.Width, size.Height );
        using var canvas = new SKCanvas( bitmap );
        using var text = new SkiaTextLayoutEngine( );
        var scene = Scene.CreateFirstPage( ) with
        {
            Shapes = [shape],
            QuestionNotes = ImmutableDictionary<ShapeId, string>.Empty.Add( shape.Id, "移动到左边" )
        };
        var marks = QuestionMarksVisual.Create( scene, ImmutableDictionary<AssetId, AssetInfo>.Empty, [shape.Id], new( new( 800, 600 ) ), null,
            KindCatalog.Create( ), new( text, static _ => null ) );
        Assert.NotNull( marks );
        var hovered = marks with { HoveredBadgeIndex = 0 };
        using var badges = new QuestionBadgeLayer( );
        var damage = new DamageRegions( );
        damage.Add( new Rect2( 0, 0, size.Width, size.Height ) );

        void Frame( )
        {
            badges.Update( marks, size, 1, text, damage );
            badges.Paint( canvas, damage );
        }

        void HoverFrame( )
        {
            badges.Update( hovered, size, 1, text, damage );
            badges.Paint( canvas, damage );
        }

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) =>
        {
            Frame( );
            HoverFrame( );
        } );

        Assert.Equal( 0, bytes );
        Assert.Equal( 1, badges.Paint( canvas, damage ) );

        var bounds = Assert.Single( marks.Badges ).Bounds;
        var x = ( int ) bounds.Center.X;
        var y = ( int ) bounds.Top - 1;
        Assert.NotEqual( 0, bitmap.GetPixel( x, y ).Alpha );

        canvas.Clear( );
        Frame( );

        Assert.Equal( 0, bitmap.GetPixel( x, y ).Alpha );
    }
}
