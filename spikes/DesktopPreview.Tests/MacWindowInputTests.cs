namespace SharpMarker.DesktopPreview.Tests;

public sealed class MacWindowInputTests
{
    [Fact]
    public void GivingUpKeyStatusOrdersTheWindowOutThenBackWithoutActivation( )
    {
        var messages = new List<string>( );

        MacWindow.RelinquishKeyboard( isKeyWindow: true, messages.Add );

        Assert.Equal( ["orderOut:", "orderFront:"], messages );
    }

    [Fact]
    public void ReleasingInputFromANonKeyWindowDoesNotChangeItsOrdering( )
    {
        var messages = new List<string>( );

        MacWindow.RelinquishKeyboard( isKeyWindow: false, messages.Add );

        Assert.Empty( messages );
    }
}
