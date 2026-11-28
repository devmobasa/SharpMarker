using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// Wayscriber's mark, drawn as vector geometry on a 48-unit grid so it stays crisp at every scale: a white marker over an
/// accent tile, writing a light ink swoosh.
/// </summary>
internal sealed class AppIcon : Control
{
    private static readonly IBrush Tile = new ImmutableSolidColorBrush( CompanionTheme.Kit.Palette.Accent );

    private static readonly IPen TileEdge = new ImmutablePen( new ImmutableSolidColorBrush( Color.FromArgb( 56, 255, 255, 255 ) ), 1 );

    private static readonly IPen Ink = new ImmutablePen( new ImmutableSolidColorBrush( Color.FromRgb( 190, 226, 255 ) ), 3.5, lineCap: PenLineCap.Round,
        lineJoin: PenLineJoin.Round );

    private static readonly IBrush Body = Brushes.White;

    private static readonly IBrush Band = new ImmutableSolidColorBrush( Color.FromRgb( 38, 98, 190 ) );

    private static readonly IBrush Nib = new ImmutableSolidColorBrush( Color.FromRgb( 190, 226, 255 ) );

    private static readonly Geometry Swoosh = Geometry.Parse( SharpMarker.Config.AppIconArtwork.Swoosh );

    // The marker is drawn upright about its own centre, tip down, then turned 45 degrees so the tip meets the swoosh.
    private static readonly Geometry Barrel = Geometry.Parse( SharpMarker.Config.AppIconArtwork.Barrel );

    private static readonly Geometry Collar = Geometry.Parse( SharpMarker.Config.AppIconArtwork.Collar );

    private static readonly Geometry Holder = Geometry.Parse( SharpMarker.Config.AppIconArtwork.Holder );

    private static readonly Geometry Tip = Geometry.Parse( SharpMarker.Config.AppIconArtwork.Tip );

    public override void Render( DrawingContext context )
    {
        var size = Math.Min( Bounds.Width, Bounds.Height );
        if ( size <= 0 )
        {
            return;
        }

        using ( context.PushTransform( Matrix.CreateScale( size / 48, size / 48 ) ) )
        {
            context.DrawRectangle( Tile, null, new RoundedRect( new Rect( 0, 0, 48, 48 ), 12 ) );
            context.DrawRectangle( null, TileEdge, new RoundedRect( new Rect( 0.5, 0.5, 47, 47 ), 11.5 ) );
            context.DrawGeometry( null, Ink, Swoosh );
            using ( context.PushTransform( Matrix.CreateRotation( Math.PI / 4 ) * Matrix.CreateTranslation( 25.5, 21.5 ) ) )
            {
                context.DrawGeometry( Body, null, Barrel );
                context.DrawGeometry( Band, null, Collar );
                context.DrawGeometry( Body, null, Holder );
                context.DrawGeometry( Nib, null, Tip );
            }
        }
    }
}

/// <summary>Small stroked glyphs on a 16-unit grid for the companion windows' icon buttons and fields.</summary>
internal static class AboutIcons
{
    internal static readonly Geometry CopyGeometry = Geometry.Parse(
        "M 5.75 3.75 L 5.75 3.25 A 1.5 1.5 0 0 1 7.25 1.75 L 12.75 1.75 A 1.5 1.5 0 0 1 14.25 3.25 L 14.25 8.75 A 1.5 1.5 0 0 1 12.75 10.25 " +
        "L 12.25 10.25 M 3.25 5.75 L 8.75 5.75 A 1.5 1.5 0 0 1 10.25 7.25 L 10.25 12.75 A 1.5 1.5 0 0 1 8.75 14.25 L 3.25 14.25 " +
        "A 1.5 1.5 0 0 1 1.75 12.75 L 1.75 7.25 A 1.5 1.5 0 0 1 3.25 5.75 Z" );

    internal static readonly Geometry CheckGeometry = Geometry.Parse( "M 3 8.5 L 6.5 12 L 13 4.5" );

    internal static readonly Geometry SearchGeometry = Geometry.Parse( "M 7 2 A 5 5 0 1 1 7 12 A 5 5 0 1 1 7 2 Z M 10.75 10.75 L 14 14" );

    internal static readonly Geometry BackGeometry = Geometry.Parse( "M 10 3.5 L 5.5 8 L 10 12.5" );

    internal static readonly Geometry OpenGeometry = Geometry.Parse(
        "M 9.25 2.25 L 13.75 2.25 L 13.75 6.75 M 13.75 2.25 L 7.75 8.25 M 12 9.75 L 12 12.25 A 1.5 1.5 0 0 1 10.5 13.75 L 3.75 13.75 " +
        "A 1.5 1.5 0 0 1 2.25 12.25 L 2.25 5.5 A 1.5 1.5 0 0 1 3.75 4 L 6.25 4" );

    /// <summary>Two overlapping sheets.</summary>
    internal static Path Copy( ) => Glyph( CopyGeometry );

    /// <summary>A check mark, shown briefly after a copy succeeds.</summary>
    internal static Path Check( ) => Glyph( CheckGeometry );

    /// <summary>A magnifier, at the start of a search field.</summary>
    internal static Path Search( ) => Glyph( SearchGeometry );

    /// <summary>A chevron pointing left, before a button that goes back.</summary>
    internal static Path Back( ) => Glyph( BackGeometry );

    /// <summary>An arrow leaving a box, after a row that opens a page in the browser.</summary>
    internal static Path Open( ) => Glyph( OpenGeometry );

    private static Path Glyph( Geometry geometry ) => new( )
    {
        Data = geometry,
        Width = 16,
        Height = 16,
        StrokeThickness = 1.5,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round,
        Stretch = Stretch.None,
        IsHitTestVisible = false
    };
}
