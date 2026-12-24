using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.AotChecks;

internal static class InteractionContracts
{
    internal static void Verify( )
    {
        var app = new InteractionController( new AppConfig( ), TimeProvider.System, new Metrics( ), new( 800, 600 ) );
        app.Execute( "enter_rectangle_mode" );
        app.Handle( new PointerButton( 1, new( 200, 200 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 2, new( 300, 250 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 3, new( 300, 250 ), MouseButton.Left, false, Modifiers.None ) );
        Require( app.State.Scene.Shapes.Length == 1, "Drawing transaction" );
        app.Execute( "enter_select_mode" );
        app.Execute( "select_all_objects" );
        var edit = app.BeginStyleEdit( )!;
        edit.Preview( "width", new PropertyValue.Number( 12 ) );
        Require( app.State.Scene.Shapes[0].Style.Width == 6, "Preview isolation" );
        edit.Commit( );
        Require( app.State.Scene.Shapes[0].Style.Width == 12, "Style commit" );
        app.Execute( "undo" );
        Require( app.State.Scene.Shapes[0].Style.Width == 6, "Style undo" );
        app.Execute( "new_scene" );
        app.Execute( "previous_scene" );
        Require( app.State.Scene.Shapes.Length == 1, "Scene ownership" );
        Require( app.Build( )
                     .Length >
                 1, "Display list" );

        Console.WriteLine( "Native interaction contracts passed" );
    }

    private static void Require( bool condition, string name )
    {
        if ( !condition )
        {
            throw new InvalidOperationException( name );
        }
    }

    private sealed class Metrics : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new( text.Length * style.Size / 2, style.Size ), [] );
    }
}
