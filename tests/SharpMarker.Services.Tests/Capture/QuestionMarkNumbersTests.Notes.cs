using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class QuestionMarkNumbersTests
{
    [Fact]
    public void NotesFollowShapesThroughErasureAndRenumberingAndStayOffTheSavedImage( )
    {
        var (s, question, desktop, png) = Open( 1 );
        DrawThreeMarks( s );
        s.Command( CommandNames.EnterSelectMode ).Press( 420, 299 ).Release( );
        var first = s.Scene.Shapes[0].Id;
        var second = s.Scene.Shapes[1].Id;
        using var before = RenderBadges( s, png );

        s.Key( "N" ).Text( "wrong colour" ).Key( TestKeys.Enter );
        using var live = RenderBadges( s, png );
        SaveControlShot( s, png, "note-caption.png" );

        Assert.Equal( "wrong colour", s.Scene.QuestionNotes[second] );
        Assert.NotEqual( before.Pixels, live.Pixels );

        s.Command( CommandNames.EnterObjectEraserMode ).Press( 442, 344 ).Release( );

        Assert.DoesNotContain( s.Scene.Shapes, shape => shape.Id == first );
        Assert.Equal( 2, s.Scene.Shapes.Length );

        s.Command( CommandNames.Undo );

        Assert.Equal( "wrong colour", s.Scene.QuestionNotes[second] );

        s.Command( CommandNames.Redo );
        using var liveAfterErase = RenderBadges( s, png );
        var visual = Assert.IsType<QuestionMarksVisual>( Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual ).Payload );
        var bundle = Submit( s, question, desktop );
        using var final = SKBitmap.Decode( bundle.Image );
        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var marks = manifest.RootElement.GetProperty( "marks" );
        var summary = File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) );

        Assert.Equal( 1, manifest.RootElement.GetProperty( "formatVersion" ).GetInt32( ) );
        Assert.Equal( 1, marks[0].GetProperty( "number" ).GetInt32( ) );
        Assert.Equal( "wrong colour", marks[0].GetProperty( "note" ).GetString( ) );
        Assert.False( marks[1].TryGetProperty( "note", out _ ) );
        Assert.Contains( "- #1 rectangle (0.32, 0.37): wrong colour", summary );
        AssertCaptionOnlyOnLiveCanvas( visual, second, liveAfterErase, final );
    }

    private static void AssertCaptionOnlyOnLiveCanvas( QuestionMarksVisual visual, ShapeId mark, SKBitmap live, SKBitmap final )
    {
        var badge = visual.Badges[0].Bounds;
        var x = ( int ) badge.Right + 6;
        var y = ( int ) badge.Center.Y;

        Assert.Equal( mark, visual.Marks[0].Shape.Id );
        Assert.NotEqual( final.GetPixel( x, y ), live.GetPixel( x, y ) );
        Assert.Equal( DesktopColor, final.GetPixel( x, y ) );
    }

    private static void SaveControlShot( Scenario s, byte[] png, string name )
    {
        if ( Environment.GetEnvironmentVariable( ScreenshotOutput ) is not { Length: > 0 } folder )
        {
            return;
        }

        using var bitmap = Render( s.App.State.Viewport, s.App.Build( ), 1, png );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        Directory.CreateDirectory( folder );
        File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
    }
}
