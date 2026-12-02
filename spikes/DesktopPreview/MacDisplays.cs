using Avalonia.Controls;
using Avalonia.Platform;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// macOS's display host: only CoreGraphics displays count, at their native backing scale, and AppKit places the drawing, sets its input
/// and the panel's window level.
/// </summary>
internal sealed class MacDisplays( Func<TopLevel?> owner ) : PreviewDisplays( owner )
{
    internal const string NativeDisplayHandle = "CGDirectDisplayID";

    public override void Place( Window window, PreviewDisplay display, bool windowed )
    {
        if ( !windowed )
        {
            MacWindow.Place( window, display );
        }
    }

    public override bool IsValid( Window window, PreviewDisplay display, bool windowed )
    {
        if ( windowed )
        {
            return base.IsValid( window, display, windowed );
        }

        return MacWindow.IsValid( window, display );
    }

    public override void SetInput( Window window, bool drawing, bool windowed )
    {
        if ( !windowed )
        {
            MacWindow.Configure( window, panel: false, passThrough: !drawing );
        }
    }

    public override void ConfigurePanel( Window window ) => MacWindow.Configure( window, panel: true, passThrough: false );

    public void SetPanelDialogMode( Window panel, bool active ) => MacWindow.SetPanelDialogMode( panel, active );

    protected override (double Scale, bool BuiltIn)? ReadScale( Screen screen, IPlatformHandle? handle )
    {
        if ( handle is not { HandleDescriptor: NativeDisplayHandle } )
        {
            return null;
        }

        return (MacWindow.BackingScale( handle.Handle ), MacWindow.IsBuiltIn( screen ));
    }
}
