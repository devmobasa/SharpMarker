using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal static class PreviewCaptureLayout
{
    internal static CaptureGeometry Geometry( MacCaptureDisplay display )
    {
        var bounds = display.Bounds;
        if ( !HasIntegralBounds( bounds ) )
        {
            throw new ArgumentException( "The display layout has invalid logical coordinates." );
        }

        return new( display.Id.ToString( CultureInfo.InvariantCulture ), checked(( int ) bounds.X), checked(( int ) bounds.Y),
            checked(( int ) bounds.Width), checked(( int ) bounds.Height), display.PixelWidth, display.PixelHeight );
    }

    internal static MacCaptureDisplay? Selected( MacDesktopSnapshot? desktop, PreviewCaptureTarget target, Size2 viewport )
    {
        var display = desktop?.Displays.SingleOrDefault( item => item.Id == target.DisplayId );
        if ( desktop is null )
        {
            display = new( target.DisplayId, new( 0, 0, viewport.Width, viewport.Height ), target.PixelWidth, target.PixelHeight );
        }

        return display is not null && display.PixelWidth == target.PixelWidth && display.PixelHeight == target.PixelHeight ? display : null;
    }

    internal static bool IsSelectableWindow( MacCaptureWindow window ) => window.Id != 0 && window.ProcessId > 0 &&
        window.ProcessId != Environment.ProcessId && window.Layer == 0 && double.IsFinite( window.Alpha ) && window.Alpha > 0 &&
        HasUsableBounds( window.Bounds );

    internal static PickerWindow[] PickerWindows( MacDesktopSnapshot desktop, MacCaptureDisplay display, Size2 viewport )
    {
        var area = Bounds( display.Bounds );
        var across = viewport.Width / area.Width;
        var down = viewport.Height / area.Height;
        var windows = new List<PickerWindow>( );
        foreach ( var window in desktop.Windows.Where( IsSelectableWindow ) )
        {
            var bounds = Bounds( window.Bounds );
            if ( bounds.Intersect( area ) is not { Width: > 0, Height: > 0 } clipped )
            {
                continue;
            }

            var visible = new Rect2( (clipped.Left - area.Left) * across, (clipped.Top - area.Top) * down,
                (clipped.Right - area.Left) * across, (clipped.Bottom - area.Top) * down );
            windows.Add( new( visible, new( ( float ) window.Bounds.Width, ( float ) window.Bounds.Height ) ) );
        }

        return windows.ToArray( );
    }

    internal static Rect2 Bounds( MacCaptureBounds bounds ) => new( ( float ) bounds.X, ( float ) bounds.Y,
        ( float ) (bounds.X + bounds.Width), ( float ) (bounds.Y + bounds.Height) );

    private static bool HasIntegralBounds( MacCaptureBounds bounds ) => HasUsableBounds( bounds ) &&
        bounds.X == Math.Truncate( bounds.X ) && bounds.Y == Math.Truncate( bounds.Y ) &&
        bounds.Width == Math.Truncate( bounds.Width ) && bounds.Height == Math.Truncate( bounds.Height );

    private static bool HasUsableBounds( MacCaptureBounds bounds ) => double.IsFinite( bounds.X ) && double.IsFinite( bounds.Y ) &&
        double.IsFinite( bounds.Width ) && double.IsFinite( bounds.Height ) && bounds.Width > 0 && bounds.Height > 0 &&
        bounds.X >= int.MinValue && bounds.Y >= int.MinValue && bounds.X + bounds.Width <= int.MaxValue && bounds.Y + bounds.Height <= int.MaxValue;
}
