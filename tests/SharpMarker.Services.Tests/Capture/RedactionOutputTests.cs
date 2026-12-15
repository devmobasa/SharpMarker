using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// What a Secure or Black-out redaction hides changes nothing that the workers deliver: screenshots, region captures, exports, the sanitized
/// copy, a copied selection, the capture bundle's marked image, a problem report's image, the frames of a replay, the pictures of a Markdown
/// export and the text that copy text from screen reads. Each output is made over three
/// versions of what lies beneath: as it is, changed only well inside the redactions, and changed only outside them. The first two must give
/// the same bytes, and the third must not, so the output is known to show what lies beneath at all. The Rendering tests hold the rows for
/// what the overlay shows and the files it writes; a new output adds a row to one of the two tables. A region capture without drawings and
/// the bundle's clean image are the desktop as it was by choice, and have no row.
/// </summary>
public sealed partial class RedactionOutputTests
{
    private const string Screenshot = nameof( Screenshot );

    private const string RegionCapture = nameof( RegionCapture );

    private const string Export = nameof( Export );

    private const string SanitizedCopy = nameof( SanitizedCopy );

    private const string SelectionImage = nameof( SelectionImage );

    private const string BundleImage = nameof( BundleImage );

    private const string ProblemReport = nameof( ProblemReport );

    private const string Replay = nameof( Replay );

    private const string Markdown = nameof( Markdown );

    private const string TextRecognition = nameof( TextRecognition );

    private const string PixelTextRecognition = nameof( PixelTextRecognition );

    private static readonly Dictionary<string, Func<RedactionMode, byte[], Task<byte[]>>> Outputs = new( )
    {
        [Screenshot] = ( mode, png ) => Task.FromResult( ScreenshotPng( mode, png ) ),
        [RegionCapture] = ( mode, png ) => Task.FromResult( RegionCapturePng( mode, png ) ),
        [Export] = ExportPngAsync,
        [SanitizedCopy] = ( mode, png ) => Task.FromResult( SanitizedCopyPng( mode, png ) ),
        [SelectionImage] = ( mode, png ) => Task.FromResult( SelectionPng( mode, png ) ),
        [BundleImage] = ( mode, png ) => Task.FromResult( BundlePng( mode, png ) ),
        [ProblemReport] = ( mode, png ) => Task.FromResult( ProblemReportPng( mode, png ) ),
        [Replay] = ( mode, png ) => Task.FromResult( ReplayFrames( mode, png ) ),
        [Markdown] = ( mode, png ) => Task.FromResult( MarkdownPng( mode, png ) ),
        [TextRecognition] = ( mode, png ) => Task.FromResult( RecognizedPng( mode, png ) ),
        [PixelTextRecognition] = ( mode, png ) => Task.FromResult( RecognizedPixels( mode, png ) )
    };

    public static TheoryData<string, RedactionMode> Cases( )
    {
        var cases = new TheoryData<string, RedactionMode>( );
        foreach ( var output in Outputs.Keys )
        {
            cases.Add( OutputCase( output, RedactionMode.Secure ) );
            cases.Add( OutputCase( output, RedactionMode.BlackOut ) );
        }

        return cases;
    }

    private static TheoryDataRow<string, RedactionMode> OutputCase( string output, RedactionMode mode )
    {
        var row = new TheoryDataRow<string, RedactionMode>( output, mode );

        return output == Markdown ? row.WithTrait( "Category", "Linux" ) : row;
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public async Task WhatARedactionHidesChangesNothingInTheOutput( string output, RedactionMode mode )
    {
        var make = Outputs[output];

        var original = await make( mode, RedactedPage.Png( Beneath.Original ) );
        var hidden = await make( mode, RedactedPage.Png( Beneath.Hidden ) );
        var shown = await make( mode, RedactedPage.Png( Beneath.Shown ) );

        Assert.True( original.AsSpan( ).SequenceEqual( hidden ), $"The {output} output changed with what the redactions hide." );
        Assert.False( original.AsSpan( ).SequenceEqual( shown ), $"The {output} output did not change with what lies outside the redactions." );
    }

    /// <summary>Copy text from screen reads the desktop with every redaction filled, so even a blurred one hides its text from recognition.</summary>
    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void TextRecognitionReadsNothingAFilteredRedactionCovers( RedactionMode mode )
    {
        var original = RecognizedPng( mode, RedactedPage.Png( Beneath.Original ) );

        var hidden = RecognizedPng( mode, RedactedPage.Png( Beneath.Hidden ) );

        Assert.Equal( original, hidden );
    }

    /// <summary>Picker coordinates belong to the desktop at 100%, so the redactions cover what they hide when the region is picked through a zoom.</summary>
    [Fact]
    public void TextRecognitionCoversTheRedactionsWhenPickedThroughAZoom( )
    {
        var zoomed = Desktop( ).ZoomAt( 2, Centre );

        var original = Recognized( Beneath.Original, zoomed );
        var hidden = Recognized( Beneath.Hidden, zoomed );
        var shown = Recognized( Beneath.Shown, zoomed );

        Assert.Equal( original, hidden );
        Assert.NotEqual( original, shown );
    }

    /// <summary>Clear of the redactions, recognition reads the frozen desktop pixel for pixel.</summary>
    [Fact]
    public void TextRecognitionReadsTheDesktopUnchangedAroundTheRedactions( )
    {
        var png = RedactedPage.Png( Beneath.Original );

        var read = RecognizedPng( RedactionMode.Secure, png );

        Assert.Equal( AroundRedactions( Pixels( png ) ), AroundRedactions( Pixels( read ) ) );
    }

    /// <summary>
    /// A display at a fractional scale can round its pixel width and height apart, so that no one scale from the view gives both. Recognition
    /// still reads it at its own pixels, with the redactions filled and the desktop clear of them as it was.
    /// </summary>
    [Theory]
    [InlineData( 2560, 1664, 1707, 1109 )]
    [InlineData( 5120, 2160, 2926, 1234 )]
    public void TextRecognitionCoversTheRedactionsOnADisplayAtAFractionalScale( int pixelWidth, int pixelHeight, int width, int height )
    {
        var png = ScenePngBuilder.Image( pixelWidth, pixelHeight, PngColor.Rgb, ScenePixels.Pattern );
        var desktop = Pixels( png );
        var view = new Viewport( new( width, height ) ) { Frozen = new( Picture, true ) };
        var source = new ScreenTextSource( Page( RedactionMode.Secure ), view, Picture );

        var read = Pixels( source.Covered( png, TestContext.Current.CancellationToken ).ToArray( ) );

        Assert.Equal( (pixelWidth, pixelHeight), (read.Width, read.Height) );
        Assert.NotEqual( Pixel( desktop, UnderRectangle ), Pixel( read, UnderRectangle ) );
        Assert.True( LowerHalf( desktop ).SequenceEqual( LowerHalf( read ) ), "Recognition read the desktop changed clear of the redactions." );
    }

    /// <summary>A page without redactions gives recognition the frozen desktop exactly as it was taken.</summary>
    [Fact]
    public void TextRecognitionReadsAPageWithoutRedactionsAsItWasFrozen( )
    {
        var png = RedactedPage.Png( Beneath.Original );
        var source = new ScreenTextSource( Session.Create( ), Desktop( ), Picture );

        var read = source.Covered( png, TestContext.Current.CancellationToken );

        Assert.Equal( png, read.ToArray( ) );
    }
}
