using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextFormattingPropertiesTests
{
    [Theory]
    [InlineData( "fontItalic", "Italic", "斜体", false )]
    [InlineData( "textHalo", "Text halo", "文本光晕", false )]
    [InlineData( "fontItalic", "Italic", "斜体", true )]
    [InlineData( "textHalo", "Text halo", "文本光晕", true )]
    public void PropertiesTogglesChangeTheSelectionAndNextTextInOneUndoStep( string id, string english, string chinese, bool useChinese )
    {
        var s = TextFormattingCommandTests.SelectedPair( );
        if ( useChinese )
        {
            s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );
        }

        s.Command( CommandNames.OpenSelectionProperties );
        var before = s.Scene;
        var undo = s.UndoCount;
        var row = s.App.Build( ).Single( node => node.Key.Owner == "properties:" + id );
        Assert.Equal( useChinese ? chinese : english, Assert.IsType<WidgetVisual>( row.Payload ).Label );
        s.Press( row.Bounds.Center.X, row.Bounds.Center.Y ).Release( );

        Assert.All( s.Scene.Shapes.OfType<TextShape>( ), shape => Assert.True( id == "fontItalic" ? shape.TextStyle.Italic : shape.TextStyle.Halo ) );
        Assert.True( id == "fontItalic" ? s.Session.Tools.Text.Italic : s.Session.Tools.Text.Halo );
        Assert.Equal( undo + 1, s.UndoCount );
        s.Key( TestKeys.Escape ).Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
    }

    [Fact]
    public void WeightPropertiesRowUsesTheSamePreviewStepAndCommitPath( )
    {
        var s = TextFormattingCommandTests.SelectedPair( ).Command( CommandNames.OpenSelectionProperties );
        var before = s.Scene;
        var row = s.App.Build( ).Single( node => node.Payload is WidgetVisual { Label: "Weight · 400…" } );
        s.Press( row.Bounds.Center.X, row.Bounds.Center.Y ).Release( ).Key( TestKeys.End );
        Assert.Contains( "palette", s.Surfaces );
        Assert.Equal( before, s.Scene );
        Assert.All( s.App.State.Preview!.Shapes.OfType<TextShape>( ), shape => Assert.Equal( 900, shape.TextStyle.Weight ) );
        s.Key( TestKeys.Enter );
        Assert.All( s.Scene.Shapes.OfType<TextShape>( ), shape => Assert.Equal( 900, shape.TextStyle.Weight ) );
        Assert.Equal( 900, s.Session.Tools.Text.Weight );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
    }
}
