using System.Globalization;
using System.IO.Compression;
using System.Text;
using Avalonia.Media.TextFormatting.Unicode;
using SharpMarker.Rendering.Bidi;

namespace SharpMarker.Rendering.Tests;

public sealed class BidiAlgorithmReferenceTests
{
    [Fact]
    public void CharacterConformanceMatchesUnicodeLevelsAndVisualOrder( )
    {
        var path = Path.Combine( AppContext.BaseDirectory, "Fixtures", "Bidi", "BidiCharacterTest.txt.gz" );
        var rows = ReadCompressedLines( path );
        var failures = new List<string>( );
        foreach ( var row in rows.Where( row => row.Length > 0 && row[0] != '#' ) )
        {
            AssertReference( row, failures );
        }

        Assert.True( failures.Count == 0, string.Join( Environment.NewLine, failures.Take( 20 ) ) );
    }

    [Fact]
    public void BidiClassSequencesMatchTheCompleteUnicodeConformanceFile( )
    {
        var path = Path.Combine( AppContext.BaseDirectory, "Fixtures", "Bidi", "BidiTest.txt.gz" );
        var failures = new List<string>( );
        var expectedLevels = Array.Empty<string>( );
        var expectedOrder = Array.Empty<string>( );
        foreach ( var row in ReadCompressedLines( path ) )
        {
            if ( row.StartsWith( "@Levels:", StringComparison.Ordinal ) )
            {
                expectedLevels = Tokens( row[8..] );

                continue;
            }

            if ( row.StartsWith( "@Reorder:", StringComparison.Ordinal ) )
            {
                expectedOrder = Tokens( row[9..] );

                continue;
            }

            if ( row.Length == 0 || row[0] == '#' || row[0] == '@' )
            {
                continue;
            }

            AssertClassSequence( row, expectedLevels, expectedOrder, failures );
        }

        Assert.True( failures.Count == 0, string.Join( Environment.NewLine, failures.Take( 20 ) ) );
    }

    private static void AssertClassSequence( string row, string[] expectedLevels, string[] expectedOrder, List<string> failures )
    {
        var fields = row.Split( ';' );
        var types = Tokens( fields[0] ).Select( ParseClass ).ToArray( );
        var paragraphModes = int.Parse( fields[1].Trim( ), NumberStyles.HexNumber, CultureInfo.InvariantCulture );
        foreach ( var (bit, level) in new[] { (1, ( sbyte ) 2), (2, ( sbyte ) 0), (4, ( sbyte ) 1) } )
        {
            if ( (paragraphModes & bit) == 0 )
            {
                continue;
            }

            var algorithm = new BidiAlgorithm( );
            algorithm.Process( types, new BidiPairedBracketType[types.Length], new int[types.Length], level, false, null, null, null );
            var actualLevels = algorithm.ResolvedLevels;
            var visual = new List<(int Index, sbyte Level)>( );
            var mismatch = new StringBuilder( );
            for ( var index = 0; index < expectedLevels.Length; index++ )
            {
                if ( expectedLevels[index] == "x" )
                {
                    continue;
                }

                var expected = sbyte.Parse( expectedLevels[index], CultureInfo.InvariantCulture );
                if ( actualLevels[index] != expected )
                {
                    mismatch.Append( $"level[{index}] expected {expected}, got {actualLevels[index]}; " );
                }

                visual.Add( (index, actualLevels[index]) );
            }

            BidiParagraph.Reorder( visual, item => item.Level );
            var actualOrder = visual.Select( item => item.Index.ToString( CultureInfo.InvariantCulture ) );
            if ( !expectedOrder.SequenceEqual( actualOrder ) )
            {
                mismatch.Append( $"order expected {string.Join( ' ', expectedOrder )}, got {string.Join( ' ', actualOrder )}; " );
            }

            if ( mismatch.Length > 0 )
            {
                failures.Add( $"mode {level}: {row} => {mismatch}" );
            }
        }
    }

    private static string[] Tokens( string values ) => values.Split( ( char[]? ) null, StringSplitOptions.RemoveEmptyEntries );

    private static IEnumerable<string> ReadCompressedLines( string path )
    {
        using var input = File.OpenRead( path );
        using var gzip = new GZipStream( input, CompressionMode.Decompress );
        using var reader = new StreamReader( gzip );

        while ( reader.ReadLine( ) is { } line )
        {
            yield return line;
        }
    }

    private static BidiClass ParseClass( string name ) => name switch
    {
        "L" => BidiClass.LeftToRight,
        "R" => BidiClass.RightToLeft,
        "AL" => BidiClass.ArabicLetter,
        "AN" => BidiClass.ArabicNumber,
        "B" => BidiClass.ParagraphSeparator,
        "BN" => BidiClass.BoundaryNeutral,
        "CS" => BidiClass.CommonSeparator,
        "EN" => BidiClass.EuropeanNumber,
        "ES" => BidiClass.EuropeanSeparator,
        "ET" => BidiClass.EuropeanTerminator,
        "FSI" => BidiClass.FirstStrongIsolate,
        "LRE" => BidiClass.LeftToRightEmbedding,
        "LRI" => BidiClass.LeftToRightIsolate,
        "LRO" => BidiClass.LeftToRightOverride,
        "NSM" => BidiClass.NonspacingMark,
        "ON" => BidiClass.OtherNeutral,
        "PDF" => BidiClass.PopDirectionalFormat,
        "PDI" => BidiClass.PopDirectionalIsolate,
        "RLE" => BidiClass.RightToLeftEmbedding,
        "RLI" => BidiClass.RightToLeftIsolate,
        "RLO" => BidiClass.RightToLeftOverride,
        "S" => BidiClass.SegmentSeparator,
        "WS" => BidiClass.WhiteSpace,
        _ => throw new InvalidDataException( $"Unknown bidi class '{name}'." )
    };

    private static void AssertReference( string row, List<string> failures )
    {
        var fields = row.Split( ';' );
        var text = DecodeText( fields[0] );
        var expected = fields[3].Split( ' ' );
        var paragraphLevel = ( sbyte ) int.Parse( fields[1], CultureInfo.InvariantCulture );
        var result = BidiParagraph.Resolve( text, paragraphLevel );
        var levels = result?.LineLevels( text, 0 ) ?? new sbyte[text.Length];
        var failure = new StringBuilder( );
        var expectedBase = int.Parse( fields[2], CultureInfo.InvariantCulture );
        if ( expectedBase != (result?.BaseLevel ?? 0) )
        {
            failure.Append( $"base level expected {expectedBase}, got {result?.BaseLevel ?? 0}; " );
        }

        var visual = new List<(int Index, sbyte Level)>( );
        var offset = 0;
        var scalar = 0;
        foreach ( var rune in text.EnumerateRunes( ) )
        {
            if ( expected[scalar] != "x" )
            {
                var expectedLevel = sbyte.Parse( expected[scalar], CultureInfo.InvariantCulture );
                if ( levels[offset] != expectedLevel )
                {
                    failure.Append( $"level[{scalar}] expected {expectedLevel}, got {levels[offset]}; " );
                }

                visual.Add( (scalar, levels[offset]) );
            }

            offset += rune.Utf16SequenceLength;
            scalar++;
        }

        BidiParagraph.Reorder( visual, item => item.Level );
        var parts = fields[4].Split( ' ', StringSplitOptions.RemoveEmptyEntries );
        var indices = parts.Select( value => int.Parse( value, CultureInfo.InvariantCulture ) );
        var expectedOrder = indices.ToArray( );
        var actualOrder = visual.Select( item => item.Index ).ToArray( );
        if ( !expectedOrder.SequenceEqual( actualOrder ) )
        {
            failure.Append( $"visual order expected {string.Join( ' ', expectedOrder )}, got {string.Join( ' ', actualOrder )}; " );
        }

        if ( failure.Length > 0 )
        {
            failures.Add( row + " => " + failure );
        }
    }

    private static string DecodeText( string codepoints )
    {
        var text = new StringBuilder( );
        foreach ( var hex in codepoints.Split( ' ' ) )
        {
            var value = int.Parse( hex, NumberStyles.HexNumber );
            text.Append( char.ConvertFromUtf32( value ) );
        }

        return text.ToString( );
    }
}
