using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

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

    [AvaloniaFact]
    public void AControlDoesNotTakeTheFocusBackInAnInactiveWindow( )
    {
        var (window, waiting, _) = Show( );
        Assert.True( window.IsActive );
        Assert.True( waiting.Focus( ) );

        using ( WaitFocus.Keep( window ) )
        {
            waiting.IsEnabled = false;

            // Keep the window visible after the headless backend delivers deactivation.
            window.Hide( );
            window.ShowActivated = false;
            window.Show( );
            Dispatcher.UIThread.RunJobs( );

            waiting.IsEnabled = true;
        }

        Assert.False( window.IsActive );
        Assert.True( window.IsVisible );
        Assert.Null( window.FocusManager?.GetFocusedElement( ) );
        window.Close( );
    }

    private static (Window Window, Button Waiting, Button Other) Show( )
    {
        // panel
        var panel = new StackPanel( );

        // waiting control
        var waiting = new Button( );

        panel.Children.Add( waiting );

        // other focus target
        var other = new Button( );

        panel.Children.Add( other );

        // window
        var window = new Window { Content = panel };

        window.Show( );

        Dispatcher.UIThread.RunJobs( );

        return (window, waiting, other);
    }
}
