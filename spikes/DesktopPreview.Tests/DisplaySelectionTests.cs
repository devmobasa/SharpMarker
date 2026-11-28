using Avalonia;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DisplaySelectionTests
{
    [AvaloniaFact]
    public void ExplicitSelectionRelocatesVisibleInkAndWaitsForTheNewDisplayFrame( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        host.Panel.SelectDisplay( DisplayTestHost.External.Id );
        Assert.True( host.Panel.IsInkVisible );
        Assert.False( host.Panel.IsDrawing );
        EditingTestHost.Pump( );
        Assert.Equal( DisplayTestHost.External.Bounds.Position, host.Displays.Window!.Position );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 800, host.Session.Target!.Width );
        Assert.Equal( 600, host.Session.Target.Height );
    }

    [AvaloniaFact]
    public void ReorderingAndUnrelatedGeometryKeepTheSelectedIdAndContact( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 100, 100 ), MouseButton.Left, true, Modifiers.None ) );
        host.Displays.Items = [DisplayTestHost.External with { Bounds = new( 1200, -300, 800, 600 ) }, DisplayTestHost.BuiltIn with { Name = "Renamed" }];
        host.Panel.RefreshDisplays( );
        Assert.Equal( DisplayTestHost.BuiltIn.Id, host.Panel.SelectedDisplay!.Id );
        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Session.Controller.HasGesture );
    }

    [AvaloniaFact]
    public void RemovalFallsBackReconnectKeepsFallbackAndZeroDisplaysRefusesDraw( )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        host.Displays.Items = [DisplayTestHost.External];
        host.Panel.RefreshDisplays( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( DisplayTestHost.External.Id, host.Panel.SelectedDisplay!.Id );
        host.Displays.Items = [DisplayTestHost.BuiltIn, DisplayTestHost.External];
        host.Panel.RefreshDisplays( );
        Assert.Equal( DisplayTestHost.External.Id, host.Panel.SelectedDisplay!.Id );
        Assert.False( host.Panel.IsInkVisible );
        host.Draw( );
        Assert.Equal( DisplayTestHost.External.Bounds.Position, host.Displays.Window!.Position );
        host.Displays.Items = [];
        host.Panel.RefreshDisplays( );
        Assert.Null( host.Panel.SelectedDisplay );
        Assert.Throws<InvalidOperationException>( ( ) => host.Panel.ExportGeometry( ) );
        Assert.False( host.Panel.IsInkVisible );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        host.Displays.Items = [DisplayTestHost.BuiltIn];
        host.Panel.RefreshDisplays( );
        Assert.False( host.Panel.IsInkVisible );
        host.Draw( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void OnlySelectedGeometryOrBackingScaleChangesHideInk( bool scale )
    {
        using var host = new DisplayTestHost( );
        host.Draw( );
        var changed = DisplayTestHost.BuiltIn with { Bounds = new( 0, -100, 1000, 700 ) };
        if ( scale )
        {
            changed = DisplayTestHost.BuiltIn with { BackingScale = 1 };
        }

        host.Displays.Items = [changed, DisplayTestHost.External];
        host.Panel.RefreshDisplays( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( changed, host.Panel.SelectedDisplay );
    }

    [AvaloniaFact]
    public void RetinaExportUsesSelectedBackingScaleEvenWhenScreenLayoutScaleIsOne( )
    {
        using var host = new DisplayTestHost( );
        var (viewport, scale) = host.Panel.ExportGeometry( );
        Assert.Equal( 2, scale );
        Assert.Equal( 960, viewport.Size.Width );
        Assert.Equal( 640, viewport.Size.Height );
        using var bitmap = SKBitmap.Decode( PreviewDrawingFiles.RenderPng( host.Session.Snapshot, viewport, scale ) );
        Assert.Equal( 1920, bitmap.Width );
        Assert.Equal( 1280, bitmap.Height );
        host.Panel.SelectDisplay( DisplayTestHost.External.Id );
        var (external, externalScale) = host.Panel.ExportGeometry( );
        Assert.Equal( 800, external.Size.Width );
        Assert.Equal( 600, external.Size.Height );
        Assert.Equal( 1, externalScale );
    }
}
