using System.Globalization;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class TextLayoutTests
{
    [Theory]
    [InlineData( "office" )]
    [InlineData( "e\u0301 café" )]
    [InlineData( "A🙂B" )]
    [InlineData( "क\u093f नमस्ते" )]
    [InlineData( "坏的路径" )]
    [InlineData( "a\ud800b" )]
    public void CaretsAreOnlyExtendedGraphemeBoundariesAndCached( string value )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var style = new TextStyle( "Sans", 24 );
        var layout = text.Layout( value, style, null );
        var expected = StringInfo
            .ParseCombiningCharacters( value )
            .Append( value.Length )
            .ToArray( );

        Assert.Equal( expected, layout
            .Lines.Single( )
            .Carets.Select( caret => caret.Offset ) );

        Assert.True( layout.Size.Width > 0 );
        Assert.True( layout.Size.Height >= 24 );
        Assert.Same( layout, text.Layout( value, style, null ) );
        var positions = layout
            .Lines.Single( )
            .Carets.Select( caret => caret.X )
            .ToArray( );

        Assert.Equal( positions.Order( ), positions );
    }

    [Theory]
    [InlineData( TextAlign.Center )]
    [InlineData( TextAlign.Right )]
    public void AlignmentMovesPaintAndCaretTogether( TextAlign align )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var style = new TextStyle( "Sans", 24 );
        var width = text.Layout( "short", style, null ).Size.Width;

        var layout = text.Layout( "short", style with { Align = align }, 200 );
        Assert.Equal( 200, layout.Size.Width );
        Assert.Equal( (200 - width) / (align == TextAlign.Center ? 2 : 1), layout
            .Lines[0]
            .Carets[0].X, 3 );
    }

    [Fact]
    public void Uax14WrappingPreservesEveryCharacterAndHardWrapsLongWords( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        const string value = "first second third超长句子abcdefghijk last ";
        var layout = text.Layout( value, new( "Sans", 18 ), 80 );
        Assert.True( layout.Lines.Length > 2 );
        Assert.Equal( value, string.Concat( layout.Lines.Select( line => line.Text ) ) );
        Assert.All( layout.Lines, line => Assert.InRange( line.Carets[^1].X, 0, 81 ) );
        var breaks = text.Layout( "\n\n", new( "Sans", 20 ), null );
        Assert.Equal( 3, breaks.Lines.Length );
        Assert.Equal( new[] { 0, 1, 2 }, breaks.Lines.Select( line => line.Offset ) );
    }

    [Fact]
    public void ContextRejectsCrossThreadUseAndReleasesEntriesOnDispose( )
    {
        var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        text.Layout( "retained", new( "Sans", 18 ), null );
        Exception? error = null;
        var worker = new Thread( ( ) => error = Record.Exception( ( ) => text.Layout( "wrong thread", new( "Sans", 18 ), null ) ) );
        worker.Start( );
        worker.Join( );
        Assert.IsType<InvalidOperationException>( error );
        text.Dispose( );
        Assert.Equal( new CacheUsage( 0, 0 ), text.Usage );
        Assert.Throws<ObjectDisposedException>( ( ) => text.Layout( "disposed", new( "Sans", 18 ), null ) );
    }
}
