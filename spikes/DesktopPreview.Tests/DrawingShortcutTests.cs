using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DrawingShortcutTests
{
    [AvaloniaTheory]
    [InlineData( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, 1 )]
    [InlineData( Key.Q, RawInputModifiers.Control, PhysicalKey.Q, 1 )]
    public void RecoveryKeyHidesInkWhenTheControlPanelHasFocus( Key key, RawInputModifiers modifiers, PhysicalKey physicalKey, int presses )
    {
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { } );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            var button = FindButton( panel, "Draw" );
            Assert.True( button.Focus( ) );
            Assert.True( panel.IsDrawing );
            for ( var press = 1; press < presses; press++ )
            {
                panel.KeyPress( key, modifiers, physicalKey, null );
                panel.KeyRelease( key, modifiers, physicalKey, null );
                Assert.True( panel.IsDrawing );
            }

            panel.KeyPress( key, modifiers, physicalKey, null );
            Assert.False( panel.IsDrawing );
            panel.KeyRelease( key, modifiers, physicalKey, null );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void ToggleHidesDrawingAndResumesItAfterHideOrPassThrough( )
    {
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { } );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.False( panel.IsDrawing );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            Click( panel, "Pass through" );
            Assert.False( panel.IsDrawing );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            Click( panel, "Hide" );
            Assert.False( panel.IsDrawing );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            panel.Dispose( );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.False( panel.IsDrawing );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private static void Click( PreviewPanel panel, string label )
    {
        var button = FindButton( panel, label );
        button.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
    }

    private static Button FindButton( PreviewPanel panel, string label ) => panel
        .GetVisualDescendants( )
        .OfType<Button>( )
        .Single( item => item.Content as string == label );
}
