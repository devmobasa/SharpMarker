using System.Collections.Immutable;
using System.Text;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The rows for the texts that the workers write beside their pictures: the document of a Markdown export, and a question bundle's list of
/// marks and its summary. A text under a Secure or Black-out redaction is replaced there, and numbers under one are left out. By choice, a
/// bundle still gives such a mark's kind, place and colour, and the note its author wrote for it.
/// </summary>
public sealed partial class RedactionOutputTests
{
    private const string BoardDocument = nameof( BoardDocument );

    private const string BundleMarks = nameof( BundleMarks );

    private const string BundleSummary = nameof( BundleSummary );

    private const string MarksFile = "marks.json";

    private const string SummaryFile = "summary.md";

    /// <summary>Two words of the same letters, and so the same width, as a bundle gives the place of a hidden mark by choice.</summary>
    private const string HiddenWord = "listen";

    private const string OtherHiddenWord = "silent";

    private const string ShownWord = "harbour";

    private const string OtherShownWord = "airport";

    private static readonly Dictionary<string, Func<RedactedContent, string>> Texts = new( )
    {
        [BoardDocument] = page => Encoding.UTF8.GetString( MarkdownFile( page, document: true ) ),
        [BundleMarks] = page => Encoding.UTF8.GetString( BundleFile( page, MarksFile ) ),
        [BundleSummary] = page => Encoding.UTF8.GetString( BundleFile( page, SummaryFile ) )
    };

    public static TheoryData<string> TextNames( )
    {
        var names = new TheoryData<string>( );
        foreach ( var output in Texts.Keys )
        {
            names.Add( Named( output, new TheoryDataRow<string>( output ) ) );
        }

        return names;
    }

    public static TheoryData<string, RedactionMode> TextCases( )
    {
        var cases = new TheoryData<string, RedactionMode>( );
        foreach ( var output in Texts.Keys )
        {
            cases.Add( Named( output, new TheoryDataRow<string, RedactionMode>( output, RedactionMode.Secure ) ) );
            cases.Add( Named( output, new TheoryDataRow<string, RedactionMode>( output, RedactionMode.BlackOut ) ) );
        }

        return cases;
    }

    [Theory]
    [MemberData( nameof( TextCases ) )]
    public void ATextUnderARedactionIsReplacedInTheOutput( string output, RedactionMode mode )
    {
        var make = Texts[output];

        var original = make( Written( mode, HiddenWord, 7, ShownWord ) );
        var hidden = make( Written( mode, OtherHiddenWord, 8, ShownWord ) );
        var shown = make( Written( mode, HiddenWord, 7, OtherShownWord ) );

        Assert.Equal( original, hidden );
        Assert.NotEqual( original, shown );
        Assert.Contains( ShownWord, original, StringComparison.Ordinal );
        Assert.Contains( "redacted", original, StringComparison.Ordinal );
        Assert.DoesNotContain( HiddenWord, original, StringComparison.Ordinal );
    }

    /// <summary>The hidden shapes of the two versions differ in colour, which a bundle gives by choice, so that is made the same first.</summary>
    [Theory]
    [MemberData( nameof( TextNames ) )]
    public void WhatTheRedactionsOfARandomPageHideChangesNothingInTheText( string output )
    {
        var make = Texts[output];

        RedactedStacks.Pages.Sample( pieces =>
        {
            var original = make( RedactedStacks.Content( pieces, changed: false ) );
            var hidden = make( RedactedStacks.Content( pieces, changed: true ) );

            Assert.Equal( original.Replace( RedactedStacks.Secret.ToHex( ), RedactedStacks.ChangedSecret.ToHex( ), StringComparison.Ordinal ), hidden );
        }, iter: GeneratedPages, threads: 1 );
    }

    /// <summary>A text, a callout and a numbered arrow under the rectangle redaction, and a text clear of both redactions.</summary>
    private static RedactedContent Written( RedactionMode mode, string hidden, int number, string shown )
    {
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Callout );

        var callout = new CalloutShape { Id = ShapeId.New( ), Placement = new( new( 90, 110 ), 0 ), Style = style, Radius = 10, Number = number };
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = style,
            Start = new( 80, 90 ),
            End = new( 130, 90 ),
            Label = number
        };

        ImmutableArray<Shape> shapes =
        [
            RedactedShapes.Text( new( 60, 60 ), hidden, RedactedShapes.Dark ), callout, arrow,
            RedactedShapes.Text( new( 240, 60 ), shown, RedactedShapes.Dark ), .. RedactedPage.Redactions( mode )
        ];

        return new( shapes, RedactedPage.Png( Beneath.Original ), RedactedPage.Halos );
    }
}
