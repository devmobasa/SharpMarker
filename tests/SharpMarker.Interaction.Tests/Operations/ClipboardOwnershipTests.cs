using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ClipboardOwnershipTests
{
    [Fact]
    public void PickerCopyHasOneOwnerAndClosingThePickerCancelsIt( )
    {
        var scenario = Scenario.Start( );
        scenario.App.OpenColorPicker( );
        scenario.Key( TestKeys.CtrlC );
        var copy = Assert.Single( scenario.Effects.OfType<ClipboardWrite>( ) );

        scenario.Key( TestKeys.CtrlC );
        Assert.Single( scenario.Effects.OfType<ClipboardWrite>( ) );
        scenario.Key( TestKeys.Escape );
        Assert.Contains( scenario.Effects, effect => effect is CancelOperation canceled && canceled.Operation == copy.Operation );
    }
}
