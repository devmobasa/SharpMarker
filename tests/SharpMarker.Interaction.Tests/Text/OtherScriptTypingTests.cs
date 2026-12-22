using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class OtherScriptTypingTests
{
    /// <summary>With a Russian layout the platform sends the Latin key that shortcuts match, and the Cyrillic letter as the text.</summary>
    [Fact]
    public void LettersOfAnotherScriptRunShortcutsOnTheCanvasAndTypeThemselvesInATextBox( )
    {
        var s = Scenario.Start( );
        s.Send( new KeyEvent( 0, KeyCode.H, "р", true, false, Modifiers.None ) );
        Assert.Equal( Tool.Highlighter, s.Session.Tools.CurrentTool );

        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 250 )
            .Release( );

        foreach ( var (key, letter) in new[] { (KeyCode.H, "р"), (KeyCode.E, "у"), (KeyCode.C, "с") } )
        {
            s.Send( new KeyEvent( 0, key, letter, true, false, Modifiers.None ) );
        }

        s.Key( TestKeys.Enter );
        Assert.Equal( "рус", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }
}
