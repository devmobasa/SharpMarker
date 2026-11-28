using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ShortcutRecordingTests
{
    [AvaloniaTheory]
    [InlineData( "Toggle", "Record shortcut…" )]
    [InlineData( "Hold", "Record Hold to draw…" )]
    [InlineData( "Stroke", "Record Draw one stroke…" )]
    [InlineData( "Passthrough", "Record Toggle passthrough…" )]
    public async Task EveryActionHasIndependentRecordingAndEscapeCancellation( string name, string recordLabel )
    {
        var action = Enum.Parse<PreviewShortcutAction>( name );
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        var gesture = new PreviewShortcut( Key.J, KeyModifiers.Control );
        Click( host.Panel, recordLabel );
        host.Panel.KeyPress( Key.J, RawInputModifiers.Control, PhysicalKey.J, null );
        host.Panel.KeyRelease( Key.J, RawInputModifiers.Control, PhysicalKey.J, null );
        Assert.False( host.Panel.IsInkVisible );
        Assert.DoesNotContain( gesture, host.Registrar.Active.Keys );
        Click( host.Panel, recordLabel );
        host.Panel.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
        host.Panel.KeyRelease( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
        var apply = ApplyLabel( name );
        Click( host.Panel, apply );
        await WaitForBindingAsync( host.Panel, action, gesture );
        Assert.Equal( gesture, PreviewFileIO.LoadShortcuts( host.Path ).Get( action ) );
        Assert.Contains( gesture, host.Registrar.Active.Keys );
    }

    [AvaloniaFact]
    public async Task RecordingAnAlreadyRegisteredChordRecordsThatChordInsteadOfInvokingIt( )
    {
        using var host = new ShortcutBindingHost( );
        await host.ConfigureAsync( );
        Click( host.Panel, "Record Draw one stroke…" );
        host.Deliver( ShortcutBindingTests.Hold, true );
        host.Deliver( ShortcutBindingTests.Hold, false );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Contains( host.Panel.GetVisualDescendants( ).OfType<TextBlock>( ),
            item => item.Text == (OperatingSystem.IsWindows( )
                ? "Draw one stroke (global) · Ctrl+H. Choose Apply to save."
                : "Draw one stroke: Ctrl+H — choose Apply shortcut") );
        Click( host.Panel, "Apply Draw one stroke" );
        Assert.Contains( "already assigned", host.Panel.ShortcutStatus );
        Assert.Equal( ShortcutBindingTests.Stroke, host.Panel.Shortcuts.ShortcutFor( PreviewShortcutAction.Stroke ) );
    }

    private static string ApplyLabel( string name ) => name switch
    {
        "Toggle" => "Apply shortcut",
        "Hold" => "Apply Hold to draw",
        "Stroke" => "Apply Draw one stroke",
        "Passthrough" => "Apply Toggle passthrough",
        _ => throw new ArgumentOutOfRangeException( nameof( name ) )
    };

    private static void Click( PreviewPanel panel, string label )
    {
        var button = panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( item => item.Content as string == label );

        button.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
        EditingTestHost.Pump( );
    }

    private static async Task WaitForBindingAsync( PreviewPanel panel, PreviewShortcutAction action, PreviewShortcut gesture )
    {
        using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( SaveTimeoutSeconds ) );
        while ( panel.Shortcuts.ShortcutFor( action ) != gesture )
        {
            await Task.Delay( SavePollMilliseconds, timeout.Token );
            EditingTestHost.Pump( );
        }
    }

    private const int SaveTimeoutSeconds = 5;

    private const int SavePollMilliseconds = 10;
}
