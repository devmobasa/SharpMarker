using CsCheck;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// What a Secure or Black-out redaction hides changes nothing a page shows on screen or writes to a file. Each output is made over three
/// versions of what lies beneath: as it is, changed only well inside the redactions, and changed only outside them. The first two must give
/// the same bytes, and the third must not, so the output is known to show what lies beneath at all. The page has nothing but its redactions, or
/// ink and text above them whose halos look at what is beneath, or a blur and a pixelate partly below them. Random pages then mix all of these
/// with pictures and hidden shapes. Blur and pixelate show what they cover, filtered, by design, but nothing that a Secure or Black-out
/// redaction hides as well. The Services tests hold the rows for what workers deliver; a new output adds a row to one of the two tables.
/// </summary>
public sealed partial class RedactionOutputTests
{
    /// <summary>How many random pages each output is made of, twice each.</summary>
    private const int GeneratedPages = 25;

    private const string LiveFrame = nameof( LiveFrame );

    private const string MovedFrame = nameof( MovedFrame );

    private const string ArrivingPictures = nameof( ArrivingPictures );

    private const string DraggingBeneath = nameof( DraggingBeneath );

    private const string LiveInk = nameof( LiveInk );

    private const string LivePressureInk = nameof( LivePressureInk );

    private const string ZoomedFrame = nameof( ZoomedFrame );

    private const string ZoomingOut = nameof( ZoomingOut );

    private const string ZoomingOutFast = nameof( ZoomingOutFast );

    private const string Panning = nameof( Panning );

    private const string SwitchSlide = nameof( SwitchSlide );

    private const string SwitchFade = nameof( SwitchFade );

    private const string SwitchFromCard = nameof( SwitchFromCard );

    private const string SwitchFromAnotherView = nameof( SwitchFromAnotherView );

    private const string Spotlight = nameof( Spotlight );

    private const string Thumbnail = nameof( Thumbnail );

    private const string Png = nameof( Png );

    private const string Pdf = nameof( Pdf );

    private const string Svg = nameof( Svg );

    private static readonly Dictionary<string, Func<RedactedContent, byte[]>> Outputs = new( )
    {
        [LiveFrame] = page => Frame( page, Desktop( ) ),
        [MovedFrame] = FrameAfterMove,
        [ArrivingPictures] = FrameAsPicturesArrive,
        [DraggingBeneath] = DragFrame,
        [LiveInk] = page => InkFrame( page, pressure: false ),
        [LivePressureInk] = page => InkFrame( page, pressure: true ),
        [ZoomedFrame] = page => Frame( page, Desktop( ).ZoomAt( 2, Centre ) ),
        [ZoomingOut] = page => ZoomOutFrame( page, DisplayRefreshHz ),
        [ZoomingOutFast] = page => ZoomOutFrame( page, FastRefreshHz ),
        [Panning] = PanFrame,
        [SwitchSlide] = page => SwitchFrame( page, new( ) ),
        [SwitchFade] = page => SwitchFrame( page, new( Fade: true ) ),
        [SwitchFromCard] = page => SwitchFrame( page, new( Card: new( 150, 120, 250, 195 ) ) ),
        [SwitchFromAnotherView] = page => SwitchFrame( page, new( Repainted: true ) ),
        [Spotlight] = SpotlightFrame,
        [Thumbnail] = ThumbnailFrame,
        [Png] = PngExport,
        [Pdf] = PdfExport,
        [Svg] = SvgExport
    };

    public static TheoryData<string> Names( ) => [.. Outputs.Keys];

    public static TheoryData<string, RedactionMode, RedactedMarks> Cases( )
    {
        var cases = new TheoryData<string, RedactionMode, RedactedMarks>( );
        foreach ( var output in Outputs.Keys )
        {
            foreach ( var marks in Enum.GetValues<RedactedMarks>( ) )
            {
                cases.Add( output, RedactionMode.Secure, marks );
                cases.Add( output, RedactionMode.BlackOut, marks );
            }
        }

        return cases;
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void WhatARedactionHidesChangesNothingInTheOutput( string output, RedactionMode mode, RedactedMarks marks )
    {
        var make = Outputs[output];

        var original = make( RedactedPage.Content( mode, marks, Beneath.Original ) );
        var hidden = make( RedactedPage.Content( mode, marks, Beneath.Hidden ) );
        var shown = make( RedactedPage.Content( mode, marks, Beneath.Shown ) );

        Assert.True( original.AsSpan( ).SequenceEqual( hidden ), $"The {output} output changed with what the redactions hide." );
        Assert.False( original.AsSpan( ).SequenceEqual( shown ), $"The {output} output did not change with what lies outside the redactions." );
    }

    [Theory]
    [MemberData( nameof( Names ) )]
    public void WhatTheRedactionsOfARandomPageHideChangesNothingInTheOutput( string output )
    {
        var make = Outputs[output];

        RedactedStacks.Pages.Sample( pieces =>
        {
            var original = make( RedactedStacks.Content( pieces, changed: false ) );
            var hidden = make( RedactedStacks.Content( pieces, changed: true ) );

            Assert.True( original.AsSpan( ).SequenceEqual( hidden ), $"The {output} output changed with what the redactions hide." );
        }, iter: GeneratedPages, threads: 1 );
    }
}
