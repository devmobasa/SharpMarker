using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class SelectionImageTests
{
    [Fact]
    public void CopyAsImageKeepsTheWholeStrokeAndTransparentMarginsAtOutputScale( )
    {
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), 0 ),
            Size = new( 80, 50 ),
            Style = new( new( 255, 0, 0 ), 4, new( 255, 0, 0 ), 1, LineCap.Round, LineJoin.Round ),
            Locked = true
        };

        var bytes = SelectionImageExporter.Render( [shape], ImmutableDictionary<AssetId, AssetInfo>.Empty, _ => null, 2,
            stop: TestContext.Current.CancellationToken );

        using var bitmap = SKBitmap.Decode( bytes );
        Assert.Equal( 184, bitmap.Width );
        Assert.Equal( 124, bitmap.Height );
        Assert.Equal( ( byte ) 0, bitmap.GetPixel( 0, 0 )
            .Alpha );

        Assert.Equal( SKColors.Red, bitmap.GetPixel( 92, 62 ) );
        Assert.Equal( ( byte ) 0, bitmap.GetPixel( 183, 123 )
            .Alpha );
    }

    /// <summary>In High contrast a copy keeps the colours its ink has on the whiteboard it came from, though the picture has no board.</summary>
    [Fact]
    public void CopyAsImageShowsInkAsOnTheBoardItCameFrom( )
    {
        var yellow = new Rgba( 255, 220, 0 );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), 0 ),
            Size = new( 80, 50 ),
            Style = new( yellow, 4, yellow, 1, LineCap.Round, LineJoin.Round )
        };

        var whiteboard = Backdrop.Of( BoardLook.Transparent, new BoardBackground( BoardColors.Whiteboard ) );

        var bytes = SelectionImageExporter.Render( [shape], ImmutableDictionary<AssetId, AssetInfo>.Empty, _ => null, 1,
            stop: TestContext.Current.CancellationToken, colors: SharpMarker.Interaction.Canvas.InkColors.HighContrast.Over( whiteboard ) );

        using var bitmap = SKBitmap.Decode( bytes );
        var shown = SharpMarker.Interaction.Canvas.InkColors.HighContrast.Ink( yellow, whiteboard );
        Assert.Equal( new SKColor( shown.R, shown.G, shown.B ), bitmap.GetPixel( 46, 31 ) );
    }

    [Fact]
    public void ASelectionWithAMissingImageCannotBeCopiedAsAPlaceholder( )
    {
        var id = new AssetId( new string( 'a', 64 ) );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), 0 ),
            Size = new( 80, 50 ),
            Asset = id,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Image )
        };

        var metadata = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( id, new( id, "image/png", 80, 50, 100 ) );
        Assert.Throws<IOException>( ( ) => SelectionImageExporter.Render( [shape], metadata, _ => null, 1, stop: TestContext.Current.CancellationToken ) );
    }
}
