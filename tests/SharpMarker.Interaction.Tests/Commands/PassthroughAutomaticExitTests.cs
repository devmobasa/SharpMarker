using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Passthrough ends by itself once it can no longer work, as when its chip no longer fits the output or a modal surface opens. That end
/// finishes the text being typed as leaving any other way does, and the change that caused it returns what the finish tells the App; a
/// change that returns nothing leaves it to the next one, and preparing to shut down takes it too.
/// </summary>
public sealed class PassthroughAutomaticExitTests
{
    private const string PendingCut = "pending cut";

    [Fact]
    public void ShrinkingTheOutputBelowTheChipCancelsACutStillCopying( )
    {
        var s = CutWhileTypingInPassthroughDrawing( );
        var cut = Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );

        var resized = s.App.ResizeViewport( new( 100, 400 ) );

        Assert.False( s.App.Passthrough );
        Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: PendingCut } );
        Assert.Contains( new CancelOperation( cut.Operation ), resized.Effects );
    }

    [Fact]
    public void OpeningTheColourPickerCancelsACutStillCopying( )
    {
        var s = CutWhileTypingInPassthroughDrawing( );
        var cut = Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );

        var opened = s.App.OpenColorPicker( );

        Assert.False( s.App.Passthrough );
        Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: PendingCut } );
        Assert.Contains( new CancelOperation( cut.Operation ), opened.Effects );
    }

    /// <summary>
    /// A notice told from outside settles without an outcome; once passthrough can no longer be supported it ends there, and the cancellation
    /// waits for the next change. Shutdown is the last one, so preparing for it sends the cancellation.
    /// </summary>
    [Fact]
    public void PreparingToShutDownCancelsACutWhoseAutomaticExitStillWaits( )
    {
        var s = CutWhileTypingInPassthroughDrawing( );
        var cut = Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );

        s.App.PassthroughSupported = false;
        s.App.Tell( "Told from outside" );
        Assert.False( s.App.Passthrough );

        var shutdown = s.App.PrepareShutdown( );

        Assert.Contains( new CancelOperation( cut.Operation ), shutdown.Effects );
    }

    /// <summary>Text typed in passthrough drawing and cut, with the cut's copy still under way: nothing here completes it.</summary>
    private static Scenario CutWhileTypingInPassthroughDrawing( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;

        return s
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 350 )
            .Release( )
            .Text( PendingCut )
            .Key( "Ctrl+A" )
            .Key( "Ctrl+X" );
    }
}
