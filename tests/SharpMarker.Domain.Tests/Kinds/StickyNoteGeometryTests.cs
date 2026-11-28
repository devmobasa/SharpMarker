using System.Collections.Immutable;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class StickyNoteGeometryTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new WrappingCells( ), _ => null );

    private static readonly Rgba Yellow = new( 255, 240, 140 );

    [Fact]
    public void NewTextHasAContrastingHaloButANoteKeepsItsTextPlain( )
    {
        var tools = Session.Create( ).Tools;

        Assert.True( tools.Text.Halo );
        Assert.False( StickyNotes.Create( tools, Yellow )
            .TextStyle.Halo );
    }

    [Fact]
    public void ABackgroundPadsTheLayoutAndAWrappedNoteKeepsThreeLines( )
    {
        Assert.Equal( new Rect2( 0, 0, 40, 20 ), Bounds( Text( "abcd" ) ) );
        Assert.Equal( new Rect2( -10, -10, 50, 30 ), Bounds( Text( "abcd", Yellow ) ) );
        Assert.Equal( new Rect2( -10, -10, 230, 70 ), Bounds( Text( "abcd", Yellow, 220 ) ) );
        Assert.Equal( new Rect2( -10, -10, 230, 90 ), Bounds( Text( "a\nb\nc\nd", Yellow, 220 ) ) );

        var small = new TextStyle( "Sans", 8, Background: Yellow );
        Assert.Equal( 6, TextBackdrop.Padding( small ) );
        Assert.Equal( 4, TextBackdrop.CornerRadius( small ) );
        Assert.Equal( 6, TextBackdrop.CornerRadius( new TextStyle( "Sans", 20 ) ) );
    }

    [Fact]
    public void ThePaddingIsPartOfTheHitArea( )
    {
        var note = Text( "abcd", Yellow, 220 ) with { Placement = new( new( 100, 100 ), 0 ) };
        var plain = note with { TextStyle = note.TextStyle with { Background = null } };

        Assert.True( Kinds.WorldHitTest( note, new( 92, 92 ), 0, Context ) );
        Assert.True( Kinds.WorldHitTest( note, new( 300, 165 ), 0, Context ) );
        Assert.False( Kinds.WorldHitTest( plain, new( 92, 92 ), 0, Context ) );
        Assert.False( Kinds.WorldHitTest( note, new( 85, 92 ), 0, Context ) );
    }

    [Fact]
    public void ChangingTheBackgroundKeepsTheFirstBaselineInPlaceAtAnyRotation( )
    {
        var plain = Text( "first line", null, 220 ) with { Placement = new( new( 80, 60 ), 0.4f ) };
        var kind = Kinds.For( plain );

        var note = kind.SetProperty( plain, new( "background" ), new PropertyValue.Color( Yellow ), Context );
        Assert.Equal( Yellow, Assert.IsType<TextShape>( note )
            .TextStyle.Background );

        AssertNear( Baseline( plain ), Baseline( note ) );

        var removed = kind.SetProperty( note, new( "background" ), new PropertyValue.Color( null ), Context );
        Assert.Null( Assert.IsType<TextShape>( removed )
            .TextStyle.Background );

        AssertNear( plain.Placement.Origin, removed.Placement.Origin );
    }

    [Fact]
    public void ResizingANoteScalesTextAndKeepsTheWrapInsideThePaddedCard( )
    {
        var note = Text( "abcd", Yellow, 220 );
        var kind = Kinds.For( note );
        var from = kind.LocalBounds( note, Context );

        var resized = Assert.IsType<TextShape>( kind.Resize( note, from, new( -10, -10, 470, 150 ), new( ResizeAnchor.TopLeft, true ), Context ) );
        Assert.Equal( 40, resized.TextStyle.Size );
        Assert.Equal( 440, resized.WrapWidth );
        Assert.Equal( 480, kind.LocalBounds( resized, Context )
            .Width, 3 );
    }

    [Fact]
    public void ANoteIsAnOrdinaryValidTextShapeWithReadableInk( )
    {
        var tools = ToolSettings.Create( );
        var note = StickyNotes.Create( tools, Yellow ) with { Text = "remember" };
        Assert.Equal( "text", Kinds.For( note )
            .TypeName );

        Assert.Equal( new Rgba( 32, 33, 36 ), note.Style.Stroke );
        Assert.Equal( 1, note.Style.Opacity );
        Assert.Equal( 220, note.WrapWidth );
        Assert.Equal( 440, StickyNotes.WrapWidth( 40 ) );
        Assert.Equal( tools.Text with { Halo = false, Background = Yellow }, note.TextStyle );
        Assert.InRange( StickyNotes.Colors.Length, 4, 6 );
        Assert.Equal( Yellow, StickyNotes.DefaultColor );

        var scene = Scene.Create( "Notes" ) with { Shapes = [note] };
        var document = (Session.Create( )
                .Document with
        {
            Scenes = [scene]
        }).Activate( scene.Id );

        Assert.Empty( DocumentValidator.Validate( document, Kinds ) );
    }

    private static TextShape Text( string text, Rgba? background = null, float? wrap = null ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = new( new Rgba( 32, 33, 36 ), 1, null, 1, LineCap.Round, LineJoin.Round ),
        Text = text,
        TextStyle = new( "Sans", 20, Background: background ),
        WrapWidth = wrap
    };

    private static Rect2 Bounds( Shape shape ) => Kinds
        .For( shape )
        .LocalBounds( shape, Context );

    private static Point2 Baseline( Shape shape )
    {
        var geometry = TextKind.CaretGeometry( shape, Context );

        return geometry.Transform.Transform( new Point2( 0, 20 ) );
    }

    private static void AssertNear( Point2 expected, Point2 actual )
    {
        Assert.InRange( actual.X, expected.X - 0.001f, expected.X + 0.001f );
        Assert.InRange( actual.Y, expected.Y - 0.001f, expected.Y + 0.001f );
    }

    /// <summary>Fixed cells that, like the real engine, are at least as wide as the wrap width.</summary>
    private sealed class WrappingCells : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null )
        {
            var lines = text.Split( '\n' );
            var rows = ImmutableArray.CreateBuilder<TextLine>( );
            var offset = 0;
            for ( var index = 0; index < lines.Length; index++ )
            {
                var carets = Enumerable
                    .Range( 0, lines[index].Length + 1 )
                    .Select( cell => new CaretStop( offset + cell, cell * style.Size / 2 ) );

                rows.Add( new( lines[index], offset, (index + 1) * style.Size, [.. carets], index * style.Size, style.Size ) );
                offset += lines[index].Length + 1;
            }

            var width = MathF.Max( lines.Max( line => line.Length ) * style.Size / 2, wrapWidth ?? 0 );

            return new( new( width, lines.Length * style.Size ), rows.ToImmutable( ) );
        }
    }
}
