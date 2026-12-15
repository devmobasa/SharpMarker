using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// What a Secure or Black-out redaction hides changes nothing a page shows on screen or writes to a file. Each output is made over three
/// versions of what lies beneath: as it is, changed only well inside the redactions, and changed only outside them. The first two must give
/// the same bytes, and the third must not, so the output is known to show what lies beneath at all. Blur and pixelate show what they cover,
/// filtered, by design. The Services tests hold the rows for what workers deliver; a new output adds a row to one of the two tables.
/// </summary>
public sealed partial class RedactionOutputTests
{
    private const string LiveFrame = nameof( LiveFrame );

    private const string ZoomedFrame = nameof( ZoomedFrame );

    private const string ZoomingOut = nameof( ZoomingOut );

    private const string ZoomingOutFast = nameof( ZoomingOutFast );

    private const string Panning = nameof( Panning );

    private const string Spotlight = nameof( Spotlight );

    private const string Thumbnail = nameof( Thumbnail );

    private const string Png = nameof( Png );

    private const string Pdf = nameof( Pdf );

    private const string Svg = nameof( Svg );

    private static readonly Dictionary<string, Func<RedactionMode, byte[], byte[]>> Outputs = new( )
    {
        [LiveFrame] = ( mode, png ) => Frame( mode, png, Desktop( ) ),
        [ZoomedFrame] = ( mode, png ) => Frame( mode, png, Desktop( ).ZoomAt( 2, Centre ) ),
        [ZoomingOut] = ( mode, png ) => ZoomOutFrame( mode, png, DisplayRefreshHz ),
        [ZoomingOutFast] = ( mode, png ) => ZoomOutFrame( mode, png, FastRefreshHz ),
        [Panning] = PanFrame,
        [Spotlight] = SpotlightFrame,
        [Thumbnail] = ThumbnailFrame,
        [Png] = PngExport,
        [Pdf] = PdfExport,
        [Svg] = SvgExport
    };

    public static TheoryData<string, RedactionMode> Cases( )
    {
        var cases = new TheoryData<string, RedactionMode>( );
        foreach ( var output in Outputs.Keys )
        {
            cases.Add( output, RedactionMode.Secure );
            cases.Add( output, RedactionMode.BlackOut );
        }

        return cases;
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void WhatARedactionHidesChangesNothingInTheOutput( string output, RedactionMode mode )
    {
        var make = Outputs[output];

        var original = make( mode, RedactedPage.Png( Beneath.Original ) );
        var hidden = make( mode, RedactedPage.Png( Beneath.Hidden ) );
        var shown = make( mode, RedactedPage.Png( Beneath.Shown ) );

        Assert.True( original.AsSpan( ).SequenceEqual( hidden ), $"The {output} output changed with what the redactions hide." );
        Assert.False( original.AsSpan( ).SequenceEqual( shown ), $"The {output} output did not change with what lies outside the redactions." );
    }
}
