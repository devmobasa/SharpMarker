using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Platform.Wayland;

/// <summary>What the monitors of a showing ask of the runtime that owns them; every call is on the owner thread.</summary>
internal interface IMonitorSpanOwner : IMonitorPolicyOwner
{
    /// <summary>How the toolbar's surface asks for the keyboard: normally, or in passthrough only while its drawing owns input.</summary>
    OverlayKeyboard KeyboardMode( );

    /// <summary>A shell role for another of the overlay's surfaces, in the protocol the showing uses.</summary>
    IWaylandShellAdapter CreateShell( );

    /// <summary>Every monitor paints again with its next turn.</summary>
    void RequestFrame( );

    /// <summary>The controller learns the outputs again, and the monitors join, follow the layout and keep their pages.</summary>
    void RefreshOutputs( );

    /// <summary>Text input follows the router's text owner.</summary>
    void SynchronizeText( );

    /// <summary>The toolbar's surface dropped the frame it was waiting for; a capture restore waiting on it is settled.</summary>
    void ToolbarFrameAbandoned( );
}
