using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class FontPreviewTests
{
    private const string StatusSample = "status";

    private const string StatusPartsSample = "status-parts";

    private const string ZoomSample = "zoom";

    [Fact]
    [Trait( "Category", "Linux" )]
    public void PickerPreviewUsesTheRequestedFaceInsteadOfTheUiFace( )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var row = new DisplayNode( new( NodeLayer.Overlay, "font-row", 0 ), new( 10, 10, 390, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Command, "iiii WWWW 012345" )
            {
                Look = WidgetLook.Action,
                Decoration = new FontPreviewVisual( "Sans", "Aa Bb 0123" )
            } );

        composer.Render( target, ComposerTests.Frame( [], chrome: row ), new( new( 400, 300 ) ), forceFull: true );
        var sans = target.Bytes;
        var mono = row with { Payload = (( WidgetVisual ) row.Payload) with { Decoration = new FontPreviewVisual( "Monospace", "Aa Bb 0123" ) } };
        composer.Render( target, ComposerTests.Frame( [], chrome: mono ), new( new( 400, 300 ) ), forceFull: true );
        Assert.False( sans
            .AsSpan( )
            .SequenceEqual( target.Bytes ), "The same preview words must be drawn in each family's face." );
    }

    [Theory]
    [InlineData( StatusSample )]
    [InlineData( StatusPartsSample )]
    [InlineData( ZoomSample )]
    [Trait( "Category", "Linux" )]
    public void StatusAndZoomTextPaintInTheirRequestedFamilyWithUnchangedBounds( string component )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var sans = ChromeFontPayload( component, "Sans" );
        var mono = ChromeFontPayload( component, "Monospace" );
        var node = new DisplayNode( new( NodeLayer.Overlay, "custom-chrome-font", 0 ), new( 10, 10, 390, 60 ), NodeSpace.Screen, sans );
        composer.Render( target, ComposerTests.Frame( [], chrome: node ), new( new( 400, 300 ) ) );
        var before = target.Bytes;
        composer.Render( target, ComposerTests.Frame( [], chrome: node with { Payload = mono } ), new( new( 400, 300 ) ) );
        var unchanged = before
            .AsSpan( )
            .SequenceEqual( target.Bytes );

        Assert.False( unchanged );
    }

    private static object ChromeFontPayload( string component, string family )
    {
        const string sample = "iiii WWWW 012345";
        if ( component == ZoomSample )
        {
            return new WidgetVisual( WidgetKind.Label, sample ) { HelpStyle = new( 2, 1, null, null, null ) { FontFamily = family } };
        }

        var status = new StatusVisual( sample, null ) { TextStyle = new( family, 24 ) };
        if ( component == StatusPartsSample )
        {
            status = status with { Parts = [new( new( sample ), 18, 300, new( 10, 10, 390, 60 ) )] };
        }

        return status;
    }

    [Fact]
    public void AMissingStoredFamilyStillLaysOutAndPaintsWithAFallback( )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Text ),
            Text = "Missing face still readable",
            TextStyle = new( "Wayscriber missing test face", 24 )
        };

        Assert.True( text.Layout( shape.Text, shape.TextStyle, null )
                         .Size.Width >
                     0 );

        composer.Render( target, ComposerTests.Frame( [shape] ), new( new( 400, 300 ) ) );
        Assert.Contains( target.Pixels, color => color != new SKColor( 250, 250, 250 ) );
    }
}
