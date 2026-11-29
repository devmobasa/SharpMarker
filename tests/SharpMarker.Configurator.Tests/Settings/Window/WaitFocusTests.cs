using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

public sealed class WaitFocusTests
{
    [AvaloniaFact]
    public void AControlThatWaitedTakesTheFocusBackWhenTheWaitLeftNothingFocused( )
    {
        var (window, waiting, _) = Show( );
        Assert.True( waiting.Focus( ) );

        using ( WaitFocus.Keep( window ) )
        {
            waiting.IsEnabled = false;
            Assert.False( waiting.IsFocused );
            waiting.IsEnabled = true;
        }

        Assert.True( waiting.IsFocused );
        window.Close( );
    }

    [AvaloniaFact]
    public void AControlFocusedDuringTheWaitKeepsTheFocus( )
    {
        var (window, waiting, other) = Show( );
        Assert.True( waiting.Focus( ) );

        using ( WaitFocus.Keep( window ) )
        {
            waiting.IsEnabled = false;
            Assert.True( other.Focus( ) );
            waiting.IsEnabled = true;
        }

        Assert.True( other.IsFocused );
        window.Close( );
    }

    [AvaloniaFact]
    public void AControlStillDisabledAfterTheWaitDoesNotTakeTheFocus( )
    {
        var (window, waiting, _) = Show( );
        Assert.True( waiting.Focus( ) );

        using ( WaitFocus.Keep( window ) )
        {
            waiting.IsEnabled = false;
        }

        Assert.False( waiting.IsFocused );
        Assert.Null( window.FocusManager?.GetFocusedElement( ) );
        window.Close( );
    }

    private static (Window Window, Button Waiting, Button Other) Show( )
    {
        var waiting = new Button( );
        var other = new Button( );
        var panel = new StackPanel( );
        panel.Children.Add( waiting );
        panel.Children.Add( other );

        var window = new Window { Content = panel };
        window.Show( );

        return (window, waiting, other);
    }
}
