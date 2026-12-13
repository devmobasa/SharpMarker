using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PressureEditDamageTests
{
    internal static readonly Vector2 FractionalOffset = new( -62.25f, 175.5f );

    private const float MaximumCoverage = .01f;

    private const int RowSpacing = 30;

    private const int OuterRow = 4;

    private const int EditWidth = 6;

    private static readonly Point2 Start = new( 180, 150 );

    private static readonly Point2 End = new( 220, 150 );

    [Theory]
    [InlineData( 1, false )]
    [InlineData( 1, true )]
    [InlineData( 5f / 3, false )]
    [InlineData( 5f / 3, true )]
    [InlineData( 2, false )]
    [InlineData( 2, true )]
    public void EditingTheLastStrokeRepaintsOnlyItsArea( float scale, bool shifted )
    {
        var offset = shifted ? FractionalOffset : default;
        var view = PressureRepaintTests.View with { Offset = offset };
        var rows = Rows( offset );
        var edit = Edit( offset );
        var added = rows.Add( edit );

        using var frames = new Frames( scale );
        using var target = PressureRepaintTests.Target( scale );
        frames.Render( target, view, [] );
        frames.Render( target, view, [edit] );
        frames.Render( target, view, rows );

        var append = frames.Render( target, view, added );
        var remove = frames.Render( target, view, rows );
        var restore = frames.Render( target, view, added );

        AssertLocal( append, "append" );
        AssertLocal( remove, "remove" );
        AssertLocal( restore, "restore" );

        void AssertLocal( FrameResult result, string transition )
        {
            var bounds = result.DocumentRegions.Aggregate( default( Rect2? ), ( area, next ) => area?.Union( next ) ?? next );
            var coverage = bounds is { } box ? box.Width * box.Height / (target.Width * target.Height) : 0;
            var diagnostic = $"{transition} at {scale}× offset {offset} damaged {coverage:P3}.";

            Assert.True( coverage is > 0 and < MaximumCoverage, diagnostic );
            Assert.Contains( result.DocumentRegions, region => region.Contains( new Point2( Start.X * scale, Start.Y * scale ) ) );
            Assert.Contains( result.DocumentRegions, region => region.Contains( new Point2( End.X * scale, End.Y * scale ) ) );
        }
    }

    private static ImmutableArray<Shape> Rows( Vector2 offset )
    {
        var prototype = PressurePaintingTests.Stroke( );
        var rows = ImmutableArray.CreateBuilder<Shape>( );
        for ( var row = -OuterRow; row <= OuterRow; row++ )
        {
            rows.Add( prototype with
            {
                Id = ShapeId.New( ),
                Placement = new( new( offset.X, offset.Y + RowSpacing * row ), 0 ),
                Style = prototype.Style with { Opacity = .5f }
            } );
        }

        return rows.ToImmutable( );
    }

    private static StrokeShape Edit( Vector2 offset )
    {
        var prototype = PressurePaintingTests.Stroke( );

        return prototype with
        {
            Placement = new( new( offset.X, offset.Y ), 0 ),
            Points = [Start, End],
            Style = prototype.Style with { Width = EditWidth, Stroke = new( 255, 0, 0 ) }
        };
    }

    [Theory]
    [InlineData( StrokeHalo.Off, 1, RenderBudgets.PressureRasterBytes )]
    [InlineData( StrokeHalo.Auto, .5f, RenderBudgets.PressureRasterBytes )]
    [InlineData( StrokeHalo.On, .5f, 1 )]
    [InlineData( StrokeHalo.On, .5f, 0 )]
    public void SeparatedEditsAcrossOneStrokePreserveTheGap( StrokeHalo halo, float opacity, long budget )
    {
        const float scale = 5f / 3;
        const int repeats = 3;
        var view = PressureRepaintTests.View;
        var row = PressurePaintingTests.Stroke( );
        var ink = row with { Style = row.Style with { Opacity = opacity } };
        var left = Edit( new( -90, 0 ) );
        var right = Edit( new( 90, 0 ) );
        ImmutableArray<Shape> added = [ink, left, right];

        using var frames = new Frames( scale, halo, budget );
        using var target = PressureRepaintTests.Target( scale );
        frames.Render( target, view, [ink] );

        for ( var cycle = 0; cycle < repeats; cycle++ )
        {
            var append = frames.Render( target, view, added );
            var remove = frames.Render( target, view, [ink] );

            Assert.InRange( frames.Cache.Bytes, 0, budget );
            if ( budget == 0 )
            {
                Assert.Single( append.DocumentRegions );
                Assert.Single( remove.DocumentRegions );
            }
            else
            {
                Assert.Equal( 2, append.DocumentRegions.Length );
                Assert.Equal( 2, remove.DocumentRegions.Length );
            }
        }
    }

    [Fact]
    public void OverlaysAndPreviewsAboveInkMatchFullFrames( )
    {
        var view = PressureRepaintTests.View;
        var edit = Edit( default );
        var highlight = edit with { Id = ShapeId.New( ), Kind = StrokeKind.Highlighter, Style = edit.Style with { Opacity = .25f } };
        var blur = RedactionPaintingTests.Shape( RedactionMode.Blur ) with
        {
            Placement = new( new( 160, 130 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 80, 40 ) )
        };

        ImmutableArray<Shape> shapes = [.. Rows( default ), highlight, blur, edit];
        var move = new MoveVisual( new HashSet<ShapeId> { edit.Id }, new( 60, 10 ), null );
        var piece = edit with { Points = [Start, new( 190, 150 )] };
        var erase = new StrokeEraseVisual( StrokeEraseVisual.Empty.Pieces.Add( edit.Id, [piece] ) );

        using var frames = new Frames( 2 );
        using var target = PressureRepaintTests.Target( 2 );
        frames.Render( target, view, shapes );

        frames.Render( target, view, shapes, move );
        frames.Render( target, view, shapes, erase );
        frames.Render( target, view, shapes );

        var changed = edit with { Pressure = [1, .25f] };
        var result = frames.Render( target, view, shapes.SetItem( shapes.Length - 1, changed ) );

        AssertLocalArea( result, target );
    }

    [Fact]
    public void AlternateBuffersReturnToLocalEditsAfterPanZoomAndRefresh( )
    {
        const float scale = 2;
        var view = PressureRepaintTests.View with { Offset = FractionalOffset };
        var pan = view with { Offset = view.Offset + new Vector2( 2, 0 ) };
        var zoom = pan with { Zoom = 1.25f, Pan = new( -50, -37.5f ) };
        var rows = Rows( view.Offset );
        var added = rows.Add( Edit( view.Offset ) );
        var nodes = ComposerTests.Frame( rows );

        using var frames = new Frames( scale );
        using var first = PressureRepaintTests.Target( scale );
        using var second = PressureRepaintTests.Target( scale );
        frames.Paint( first, view, nodes );
        frames.Paint( second, view, nodes );

        var shifted = frames.Paint( first, pan, nodes );
        var append = frames.Render( second, pan, added );

        Assert.Equal( 4, Assert.Single( shifted.DocumentRegions ).Width );
        AssertLocalArea( append, second );

        frames.Render( first, zoom, added );
        var undo = frames.Paint( second, zoom, nodes );
        var refresh = frames.Paint( first, zoom, nodes, forceFull: true );
        var redo = frames.Render( second, zoom, added );

        AssertLocalArea( undo, second );
        Assert.Equal( first.Width, Assert.Single( refresh.DocumentRegions ).Width );
        AssertLocalArea( redo, second );
    }

    private static void AssertLocalArea( FrameResult result, SKBitmap target )
    {
        var bounds = Assert.Single( result.DocumentRegions );
        var coverage = bounds.Width * bounds.Height / (target.Width * target.Height);

        Assert.True( coverage is > 0 and < MaximumCoverage, $"Document damage covered {coverage:P3}." );
    }

    private sealed class Frames : IDisposable
    {
        private readonly SkiaTextLayoutEngine _text = new( ComposerTests.Font( ) );

        private readonly FrameComposer _composer;

        private readonly float _scale;

        private readonly StrokeHalo _halo;

        private readonly RenderBudgets _budgets;

        internal Frames( float scale, StrokeHalo halo = StrokeHalo.Off, long budget = RenderBudgets.PressureRasterBytes )
        {
            _scale = scale;
            _halo = halo;
            _budgets = new( PressureRasters: budget );
            _composer = Composer( );
        }

        internal CacheUsage Cache => _composer.CacheUsage.PressureRasters;

        private FrameComposer Composer( ) => new( _text, budgets: _budgets, colors: ( ) => InkColors.For( ColorProfile.Normal, _halo ) );

        internal FrameResult Render( SKBitmap target, Viewport view, ImmutableArray<Shape> shapes, ShapePreviewVisual? preview = null ) =>
            Paint( target, view, ComposerTests.Frame( shapes, preview: preview ) );

        internal FrameResult Paint( SKBitmap target, Viewport view, ImmutableArray<DisplayNode> nodes, bool forceFull = false )
        {
            var result = _composer.Render( target, nodes, view, _scale, forceFull: forceFull );

            using var fresh = Composer( );
            using var full = new SKBitmap( target.Info );
            fresh.Render( full, nodes, view, _scale, forceFull: true );

            Assert.True( full
                .GetPixelSpan( )
                .SequenceEqual( target.GetPixelSpan( ) ), $"Pixels differ at {_scale}×, {view}, {_halo}." );

            return result;
        }

        public void Dispose( )
        {
            _composer.Dispose( );
            _text.Dispose( );
        }
    }
}
