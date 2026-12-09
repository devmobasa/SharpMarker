using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class QuestionMarkNumbersTests
{
    [Fact]
    public void RemovingTheNumberKeepsTheUnderlineAndItsNoteInTheBundle( )
    {
        var (s, question, desktop, png) = Open( 1 );
        DrawThreeMarks( s );
        s.Command( CommandNames.EnterLineMode )
            .Command( CommandNames.SetColorYellow )
            .Press( 700, 475 )
            .Move( 800, 475 )
            .Release( );
        var mark = s.Scene.Shapes[^1].Id;
        var plate = BadgeBounds( s, 4 ).Center;
        s.Key( "N" ).Text( "emphasis" ).Key( TestKeys.Enter );
        var depth = s.UndoCount;

        OpenBadgeMenu( s, 4 );
        ClickMenuLabel( s, "Remove number" );
        s.Command( CommandNames.EnterPenMode );
        SaveControlShot( s, png, "unnumbered-mark.png" );

        var visible = CurrentBadges( s );
        Assert.Equal( [1, 2, 3], visible.Badges.Select( badge => badge.Number ) );
        Assert.Equal( mark, visible.Marks[^1].Shape.Id );
        Assert.Null( visible.Marks[^1].Number );
        Assert.Equal( depth + 1, s.UndoCount );

        var bundle = Submit( s, question, desktop );
        using var image = SKBitmap.Decode( bundle.Image );
        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var unnumbered = manifest.RootElement.GetProperty( "unnumbered" ).EnumerateArray( );
        var item = Assert.Single( unnumbered );
        var summary = File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) );

        Assert.Equal( 4, bundle.MarkCount );
        Assert.Equal( [1, 2, 3], manifest.RootElement.GetProperty( "marks" ).EnumerateArray( ).Select( entry => entry.GetProperty( "number" ).GetInt32( ) ) );
        Assert.Equal( "line", item.GetProperty( "kind" ).GetString( ) );
        Assert.Equal( "emphasis", item.GetProperty( "note" ).GetString( ) );
        Assert.False( item.TryGetProperty( "number", out _ ) );
        Assert.Contains( "## Not numbered\n\n- line (0.70, 0.65): emphasis", summary );
        Assert.Equal( DesktopColor, image.GetPixel( ( int ) plate.X, ( int ) plate.Y ) );
        Assert.NotEqual( DesktopColor, image.GetPixel( 750, 475 ) );
    }

    [Fact]
    public void PaletteRestoresAnUnnumberedMarkAtTheEndWithOneUndoStep( )
    {
        var (s, _, _, _) = Open( 1 );
        DrawThreeMarks( s );
        var order = MarkIds( s );
        s.App.ApplyConfiguration( new AppConfig { Daemon = new( ) { ShowQuestionMarkNumbers = false } } );
        s.Command( CommandNames.EnterSelectMode ).Press( 420, 299 ).Release( );
        s.Key( "Ctrl+K" ).Text( "Remove mark number" ).Key( TestKeys.Enter );
        var depth = s.UndoCount;

        s.Key( "Ctrl+K" ).Text( "Number this mark" ).Key( TestKeys.Enter );

        Assert.Empty( s.Scene.UnnumberedQuestionMarks );
        Assert.Equal( depth + 1, s.UndoCount );
        Assert.Equal( [order[0], order[2], order[1]], s.Scene.QuestionMarkOrder );

        s.Command( CommandNames.Undo );

        Assert.Equal( order[1], Assert.Single( s.Scene.UnnumberedQuestionMarks ) );

        s.Command( CommandNames.Redo );

        Assert.Empty( s.Scene.UnnumberedQuestionMarks );
        Assert.Equal( [order[0], order[2], order[1]], s.Scene.QuestionMarkOrder );
    }

    [Fact]
    public void RemovingTheOnlyNumberLeavesItsFormerBadgeAreaOpenForDrawing( )
    {
        var (s, _, _, _) = Open( 1 );
        s.Command( CommandNames.EnterRectangleMode ).Press( 300, 250 ).Move( 370, 320 ).Release( );
        var plate = BadgeBounds( s, 1 ).Center;

        OpenBadgeMenu( s, 1 );
        ClickMenuLabel( s, "Remove number" );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is QuestionMarksVisual );

        s.Press( plate.X, plate.Y ).Move( plate.X + 20, plate.Y + 10 ).Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 1, Assert.Single( CurrentBadges( s ).Badges ).Number );
    }
}
