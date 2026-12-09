using Avalonia;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>
/// Scrolling a page to a row before a control in it takes focus. Focus makes the page's ScrollViewer bring the control into view
/// again, measured from the last layout pass; until the page is laid out at its new offset, that measure counts the offset twice
/// and scrolls past the row, as far as the end of a long page. So both helpers lay the page out after they scroll, and the focus
/// then finds the control in view and leaves the page where it is.
/// </summary>
internal static class PageScroll
{
    /// <summary>Brings <paramref name="target"/> into view, ready for a control in it to take focus.</summary>
    internal static void BringIntoView( Control target, Rect? area = null )
    {
        if ( area is { } rectangle )
        {
            target.BringIntoView( rectangle );
        }
        else
        {
            // Avalonia reads the whole control's bounds after layout when it queues the reveal.
            target.BringIntoView( );
        }

        target.UpdateLayout( );
    }

    /// <summary>Scrolls <paramref name="scroll"/> to <paramref name="offset"/>, ready for a control in view to take focus.</summary>
    internal static void ScrollTo( ScrollViewer scroll, Vector offset )
    {
        scroll.Offset = offset;
        scroll.UpdateLayout( );
    }
}
