using CsCheck;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The palette, Help and the boards panel keep their picture until something in it changes. After any run of typing and composing, the
/// picture is the one that a panel makes which was given the same input and never drawn before.
/// </summary>
public sealed class TextFieldRebuildTests
{
    private const int Iterations = 40;

    private static readonly string[] Typed = ["p", "a", "ge", "中", "🙂", " "];

    /// <summary>One key, commit or composition; the amount picks what is typed.</summary>
    private readonly record struct Step( int Operation, int Amount );

    [Theory]
    [InlineData( CommandNames.OpenCommandPalette, "palette:" )]
    [InlineData( CommandNames.ToggleHelp, "help:" )]
    [InlineData( CommandNames.ToggleSceneList, "boards:" )]
    public void TheKeptPictureMatchesAPanelNeverDrawnBefore( string command, string owner ) => Gen
        .Select( Gen.Int[0, 7], Gen.Int[0, Typed.Length - 1], ( operation, amount ) => new Step( operation, amount ) )
        .Array[1, 12]
        .Sample( steps => Exercise( steps, command, owner ), iter: Iterations );

    private static void Exercise( Step[] steps, string command, string owner )
    {
        var session = Session.Create( );
        var kept = Open( session, command );
        Picture( kept, owner );
        for ( var count = 1; count <= steps.Length; count++ )
        {
            Send( kept, steps[count - 1] );

            var fresh = Open( session, command );
            foreach ( var step in steps.AsSpan( 0, count ) )
            {
                Send( fresh, step );
            }

            Assert.Equal( Picture( fresh, owner ), Picture( kept, owner ) );
        }
    }

    private static Scenario Open( Session session, string command ) => Scenario
        .Start( new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } }, session, new( 1280, 900 ) )
        .Command( command );

    private static void Send( Scenario s, Step step )
    {
        var text = Typed[step.Amount];
        _ = step.Operation switch
        {
            0 => s.Text( text ),
            1 or 2 => s.Send( new TextPreedit( 0, text, 0, step.Amount % (text.Length + 1) ) ),
            3 => s.Send( new TextPreedit( 0, "", 0, 0 ) ),
            4 => s.Key( TestKeys.Backspace ),
            5 => s.Key( "Left" ),
            6 => s.Key( "Ctrl+U" ),
            _ => s.Key( TestKeys.CtrlA )
        };
    }

    private static string[] Picture( Scenario s, string owner )
    {
        var picture = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) )
            .Select( node => $"{node.Key} {node.Bounds} {Describe( node.Payload )}" )
            .ToArray( );

        Assert.NotEmpty( picture );

        return picture;
    }

    private static string? Describe( object payload ) => payload is WidgetVisual widget
        ? $"{widget.Kind} {widget.Label} {widget.Detail} {widget.Focused} {widget.Clearable} {widget.Decoration}"
        : payload.ToString( );
}
