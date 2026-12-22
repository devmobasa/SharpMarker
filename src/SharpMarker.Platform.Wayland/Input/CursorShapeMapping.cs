using CursorShape;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.Platform.Wayland;

/// <summary>Maps the shared pointer and tablet cursor names to the native shape protocol, or to the overlay's own pictures.</summary>
internal static class CursorShapeMapping
{
    internal static WpCursorShapeDeviceV1.ShapeEnum ShapeFor( string name ) => name switch
    {
        LocalNames.Crosshair => WpCursorShapeDeviceV1.ShapeEnum.Crosshair,
        LocalNames.Text => WpCursorShapeDeviceV1.ShapeEnum.Text,
        InteractionTokens.TokenNames.Move => WpCursorShapeDeviceV1.ShapeEnum.Move,
        InteractionTokens.ProtocolNames.EwResize => WpCursorShapeDeviceV1.ShapeEnum.EwResize,
        InteractionTokens.ProtocolNames.NsResize => WpCursorShapeDeviceV1.ShapeEnum.NsResize,
        InteractionTokens.ProtocolNames.NeswResize => WpCursorShapeDeviceV1.ShapeEnum.NeswResize,
        InteractionTokens.ProtocolNames.NwseResize => WpCursorShapeDeviceV1.ShapeEnum.NwseResize,
        LocalNames.Pointer => WpCursorShapeDeviceV1.ShapeEnum.Pointer,
        LocalNames.Grab => WpCursorShapeDeviceV1.ShapeEnum.Grab,
        LocalNames.Grabbing => WpCursorShapeDeviceV1.ShapeEnum.Grabbing,
        _ => WpCursorShapeDeviceV1.ShapeEnum.@default
    };

    /// <summary>The overlay draws only the images that aim; the arrow stands for every other name.</summary>
    internal static CursorPicture PictureFor( string name ) => name switch
    {
        LocalNames.Crosshair => CursorPicture.Crosshair,
        LocalNames.Text => CursorPicture.TextBeam,
        _ => CursorPicture.Arrow
    };
}

file static class LocalNames
{
    internal const string Crosshair = "crosshair";

    internal const string Grab = "grab";

    internal const string Grabbing = "grabbing";

    internal const string Pointer = "pointer";

    internal const string Text = "text";
}
