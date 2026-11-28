using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class WidgetContext
{
    internal Outcome OpenChromeMenu( string pane, Rect2 anchor ) => _owner.ToolbarCommands.OpenToolbarMenu( pane, anchor, standalone: true );

    internal Outcome ChromeMenuAction( string command ) => _owner.ToolbarCommands.ChromeMenuAction( command );

    internal void PreviewToolbarSize( float scale ) => _owner.ToolbarCommands.PreviewToolbarSize( scale );

    internal Outcome KeepToolbarSize( ) => _owner.ToolbarCommands.KeepToolbarSize( );

    internal Outcome ResizeToolbar( float scale ) => _owner.ToolbarCommands.ResizeToolbar( scale );
}
