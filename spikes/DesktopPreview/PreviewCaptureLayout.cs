using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal static class PreviewCaptureLayout
{
    internal static CaptureGeometry Geometry( PreviewCaptureDisplay display )
    {
        var bounds = display.Bounds;
        if ( !HasIntegralBounds( bounds ) )
        {
            throw new ArgumentException( "The display layout has invalid logical coordinates." );
        }

        return new( display.Id.ToString( CultureInfo.InvariantCulture ), checked(( int ) bounds.X), checked(( int ) bounds.Y),
            checked(( int ) bounds.Width), checked(( int ) bounds.Height), display.PixelWidth, display.PixelHeight );
    }

    /// <summary>The target's display among the desktop's displays, or the viewport's own when there is no list; null when its pixels differ.</summary>
    internal static PreviewCaptureDisplay? Selected( ImmutableArray<PreviewCaptureDisplay>? displays, PreviewCaptureTarget target, Size2 viewport )
    {
        var display = displays?.SingleOrDefault( item => item.Id == target.DisplayId );
        if ( displays is null )
        {
            display = new( target.DisplayId, new( 0, 0, viewport.Width, viewport.Height ), target.PixelWidth, target.PixelHeight );
        }

        return display is not null && display.PixelWidth == target.PixelWidth && display.PixelHeight == target.PixelHeight ? display : null;
    }

    internal static bool IsSelectableWindow( PreviewCaptureWindow window ) => window.Id != 0 && window.ProcessId > 0 &&
        window.ProcessId != Environment.ProcessId && window.Layer == 0 && double.IsFinite( window.Alpha ) && window.Alpha > 0 &&
        HasUsableBounds( window.Bounds );

    internal static PickerWindow[] PickerWindows( PreviewDesktopSnapshot desktop, PreviewCaptureDisplay display, Size2 viewport )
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

    internal static Rect2 Bounds( PreviewCaptureBounds bounds ) => new( ( float ) bounds.X, ( float ) bounds.Y,
        ( float ) (bounds.X + bounds.Width), ( float ) (bounds.Y + bounds.Height) );

    private static bool HasIntegralBounds( PreviewCaptureBounds bounds ) => HasUsableBounds( bounds ) &&
        bounds.X == Math.Truncate( bounds.X ) && bounds.Y == Math.Truncate( bounds.Y ) &&
        bounds.Width == Math.Truncate( bounds.Width ) && bounds.Height == Math.Truncate( bounds.Height );

    private static bool HasUsableBounds( PreviewCaptureBounds bounds ) => double.IsFinite( bounds.X ) && double.IsFinite( bounds.Y ) &&
        double.IsFinite( bounds.Width ) && double.IsFinite( bounds.Height ) && bounds.Width > 0 && bounds.Height > 0 &&
        bounds.X >= int.MinValue && bounds.Y >= int.MinValue && bounds.X + bounds.Width <= int.MaxValue && bounds.Y + bounds.Height <= int.MaxValue;
}
