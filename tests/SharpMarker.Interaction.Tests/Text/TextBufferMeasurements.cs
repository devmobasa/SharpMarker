using System.Diagnostics;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

[Trait( "Category", "Measurement" )]
public sealed class TextBufferMeasurements( ITestOutputHelper output )
{
    [Theory]
    [InlineData( 1000, false )]
    [InlineData( 2000, false )]
    [InlineData( 4000, false )]
    [InlineData( 8000, false )]
    [InlineData( 10000, false )]
    [InlineData( 10000, true )]
    public void BackwardWord( int length, bool shortWord )
    {
        const string Ending = " abcdefghij";
        var text = new string( 'w', length );
        if ( shortWord )
        {
            text = $"{text[..^Ending.Length]}{Ending}";
        }

        var editor = new TextEditorBuffer( text );
        var expected = shortWord ? length - (Ending.Length - 1) : 0;

        Assert.Equal( expected, editor.Word( length, -1 ) );

        var times = new double[5];
        for ( var trial = 0; trial < times.Length; trial++ )
        {
            var start = Stopwatch.GetTimestamp( );
            var offset = editor.Word( length, -1 );
            times[trial] = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;

            Assert.Equal( expected, offset );
        }

        Array.Sort( times );
        output.WriteLine( $"Length {length}, short {shortWord}, median {times[times.Length / 2]:F4} ms" );
    }

    [Fact]
    public void TypingWithFullHistory( )
    {
        var editor = new TextEditorBuffer( "" );
        for ( var step = 0; step < 200; step++ )
        {
            editor.Replace( "x", typing: true );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var step = 0; step < 100; step++ )
        {
            editor.Replace( "x", typing: true );
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( 300, editor.Text.Length );
        output.WriteLine( $"100 unjoined keystrokes with full history allocated {allocated} bytes" );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void RetainedHistory( bool alternating )
    {
        var editor = new TextEditorBuffer( new string( 'x', TextLimits.MaximumCharacters ) );
        for ( var step = 0; step < 2000; step++ )
        {
            if ( alternating && step % 2 == 1 )
            {
                editor.Replace( "x", typing: true );
            }
            else
            {
                editor.Delete( backwards: true, word: false );
            }
        }

        var count = 0;
        var retained = 0;
        while ( editor.Undo( ) )
        {
            count++;
            retained += editor.Text.Length;
        }

        output.WriteLine( $"Alternating {alternating}, retained {retained * sizeof( char )} bytes, {count} edits" );
    }
}
