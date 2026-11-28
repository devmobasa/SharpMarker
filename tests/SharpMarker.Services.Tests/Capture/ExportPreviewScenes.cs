using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>The exports whose review previews are compared.</summary>
public enum ExportPreviewCase
{
    BoardAtDensityTwo, TransparentPageJustOverTheBounds, EveryAlphaLevelUnscaled, EveryAlphaLevelAtFourK, WideStrip, ThreeByTwoPixels,
    FrozenDesktopUnderDrawings, PicturePage, TallBoard
}

/// <summary>
/// Canvas exports whose review previews must not depend on how they are built: opaque boards and transparent pages, images, a frozen desktop,
/// sizes over, under and at odd ratios to the preview's bounds, and two 4K boards, one blank and one busy, for measurements.
/// </summary>
internal static class ExportPreviewScenes
{
    private const int FourKWidth = 3840;

    private const int FourKHeight = 2160;

    /// <summary>Every straight value against every alpha, so a transparent export carries every premultiplied pair.</summary>
    private const int AlphaLevels = 256;

    private const int PhotoWidth = 1280;

    private const int PhotoHeight = 720;

    private const int GridSpacing = 24;

    private static readonly Rgba BoardColor = new( 250, 248, 240 );

    public static ExportPreviewScene For( ExportPreviewCase which ) => which switch
    {
        ExportPreviewCase.BoardAtDensityTwo => Board( which.ToString( ), new( 960, 540 ), 1920, 1080, grid: true ),
        ExportPreviewCase.TransparentPageJustOverTheBounds => Transparent( which.ToString( ), 1601, 901 ),
        ExportPreviewCase.EveryAlphaLevelUnscaled => AlphaPage( which.ToString( ), AlphaLevels, AlphaLevels ),
        ExportPreviewCase.EveryAlphaLevelAtFourK => AlphaPage( which.ToString( ), FourKWidth, FourKHeight ),
        ExportPreviewCase.WideStrip => Board( which.ToString( ), new( 2001, 37 ), 2001, 37 ),
        ExportPreviewCase.ThreeByTwoPixels => Transparent( which.ToString( ), 3, 2 ),
        ExportPreviewCase.FrozenDesktopUnderDrawings => FrozenDesktop( which.ToString( ) ),
        ExportPreviewCase.PicturePage => PicturePage( which.ToString( ) ),
        ExportPreviewCase.TallBoard => Board( which.ToString( ), new( 900, 1700 ), 900, 1700 ),
        _ => throw new ArgumentOutOfRangeException( nameof( which ) )
    };

    /// <summary>A blank 4K board, as the earlier export trace timed it.</summary>
    public static ExportPreviewScene BlankFourK( )
    {
        var scene = Scene.Create( "Blank", new BoardBackground( BoardColor ) );
        var area = new Size2( FourKWidth, FourKHeight );

        return new( "blank 4K board", scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( area ), FourKWidth, FourKHeight );
    }

    /// <summary>A 4K board on grid paper with many strokes, shapes and text, a photo and an image with transparency.</summary>
    public static ExportPreviewScene BusyFourK( ) => Board( "busy 4K board", new( FourKWidth, FourKHeight ), FourKWidth, FourKHeight, grid: true );

    private static ExportPreviewScene Board( string name, Size2 area, int width, int height, bool grid = false )
    {
        var (photo, photoInfo) = Asset( Photo( ) );
        var (alpha, alphaInfo) = Asset( Alpha( ) );
        var shapes = ExportPreviewShapes.Busy( area, [photoInfo, alphaInfo] );
        var scene = Scene.Create( name ) with { Shapes = shapes };
        var look = new BoardLook( BoardColor, grid ? new Paper( PaperKind.Grid, GridSpacing ) : Paper.Plain );

        return new( name, scene, Backdrop.Of( look, scene.Background ), new( area ), width, height )
        {
            Metadata = Metadata( photoInfo, alphaInfo ),
            Assets = Assets( (photoInfo.Id, photo), (alphaInfo.Id, alpha) )
        };
    }

    /// <summary>A live page exported without the desktop: the drawings over transparency, with their soft edges and see-through ink.</summary>
    private static ExportPreviewScene Transparent( string name, int width, int height )
    {
        var area = new Size2( width, height );
        var scene = Scene.Create( name ) with { Shapes = ExportPreviewShapes.Busy( area, [] ) };

        return new( name, scene, Backdrop.Live, new( area ), width, height );
    }

    /// <summary>A transparent page filled by an image of every straight value at every alpha.</summary>
    private static ExportPreviewScene AlphaPage( string name, int width, int height )
    {
        var (png, info) = Asset( Alpha( ) );
        var scene = Scene.Create( name ) with { Shapes = [ExportPreviewShapes.Image( info, new( 0, 0 ), new( width, height ) )] };

        return new( name, scene, Backdrop.Live, new( new( width, height ) ), width, height )
        {
            Metadata = Metadata( info ),
            Assets = Assets( (info.Id, png) )
        };
    }

    /// <summary>An annotated export of a live page over its verified frozen desktop.</summary>
    private static ExportPreviewScene FrozenDesktop( string name )
    {
        var desktop = Photo( );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( desktop ) ) );
        var area = new Size2( PhotoWidth, PhotoHeight );
        var scene = Scene.Create( name ) with { Shapes = ExportPreviewShapes.Busy( area, [] ) };
        var viewport = new Viewport( area ) { Frozen = new( id, true ) };

        return new( name, scene, Backdrop.Live, viewport, PhotoWidth, PhotoHeight )
        {
            Assets = Assets( (id, desktop) ),
            Annotated = true
        };
    }

    /// <summary>A page whose background is a photo fitted on its underlay, with drawings over it.</summary>
    private static ExportPreviewScene PicturePage( string name )
    {
        var (photo, info) = Asset( Photo( ) );
        var area = new Size2( 2560, 1440 );
        var background = new ImageBackground( info.Id ) { Frame = new( 160, 90, 2400, 1350 ), Underlay = new Rgba( 32, 36, 48 ) };
        var scene = Scene.Create( name, background ) with { Shapes = ExportPreviewShapes.Busy( area, [] ) };

        return new( name, scene, Backdrop.Of( BoardLook.Transparent, background ), new( area ), 2560, 1440 )
        {
            Metadata = Metadata( info ),
            Assets = Assets( (info.Id, photo) )
        };
    }

    /// <summary>A screenshot-like photo: gradients under fine noise, which compresses as poorly as a real one.</summary>
    private static byte[] Photo( ) => ScenePngBuilder.Image( PhotoWidth, PhotoHeight, PngColor.Rgb, PhotoPixel );

    private static SKColor PhotoPixel( int x, int y ) => new( ( byte ) (x * 255 / PhotoWidth), ( byte ) (y * 255 / PhotoHeight), Noise( x, y ) );

    private static byte[] Alpha( ) => ScenePngBuilder.Image( AlphaLevels, AlphaLevels, PngColor.Rgba, AlphaPixel );

    private static SKColor AlphaPixel( int x, int y ) => new( ( byte ) x, ( byte ) (AlphaLevels - 1 - x), Noise( x, y ), ( byte ) y );

    private static byte Noise( int x, int y ) => ( byte ) ((x * 73856093) ^ (y * 19349663));

    private static (byte[] Png, AssetInfo Info) Asset( byte[] png )
    {
        using var decoded = SKBitmap.Decode( png );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );

        return (png, new( id, "image/png", decoded.Width, decoded.Height, png.Length ));
    }

    private static ImmutableDictionary<AssetId, AssetInfo> Metadata( params AssetInfo[] infos ) => infos.ToImmutableDictionary( info => info.Id );

    private static ImmutableDictionary<AssetId, byte[]> Assets( params (AssetId Id, byte[] Png)[] assets ) =>
        assets.ToImmutableDictionary( asset => asset.Id, asset => asset.Png );
}
