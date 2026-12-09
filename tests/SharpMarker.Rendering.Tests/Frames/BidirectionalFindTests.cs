using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed class BidirectionalFindTests
{
    [Fact]
    public void ClickingTheRightSideOfAnAlefKeepsItsInsertionAffinity( )
    {
        const string query = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Find( engine, query );
        var line = engine.Layout( query, new( "Sans", SharpMarker.Interaction.Runtime.Core.InlineTextFieldVisual.FontSize ), null ).Lines[0];
        var alef = Assert.Single( line.Spans.Where( span => span.Start == 3 && span.End == 4 ) );
        var field = app.Build( ).Single( node => node.Key.Owner == "find-text:field" );
        var point = new Point2( field.Bounds.Left + field.Offset.X + SharpMarker.Interaction.Runtime.Core.InlineTextFieldVisual.Padding + alef.Right - .1f,
            field.Bounds.Center.Y + field.Offset.Y );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 3, point, MouseButton.Left, false, Modifiers.None ) );

        Assert.Equal( 3, app.Router.TextInput!.Caret );
        app.Handle( new TextCommit( 4, "ד", 0, 0 ) );

        Assert.Equal( "ab דאבג cd", app.Router.TextInput!.Text );
    }

    private static InteractionController Find( ITextLayoutEngine engine, string query )
    {
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), engine, new( 800, 600 ), Session.Create( ) );
        app.Handle( new KeyEvent( 1, KeyCode.F, "f", true, false, Modifiers.Ctrl ) );
        app.Handle( new TextCommit( 2, query, 0, 0 ) );

        return app;
    }
}
