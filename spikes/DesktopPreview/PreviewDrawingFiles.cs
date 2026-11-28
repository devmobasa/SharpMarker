using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;

namespace SharpMarker.DesktopPreview;

internal static class PreviewDrawingFiles
{
    internal const string PngExtension = "png";

    /// <summary>
    /// How a PNG export is published: as the other exports are, replacing only a file the save dialog asked to replace, while the new file
    /// takes the folder's ordinary permissions, as a PNG export always has.
    /// </summary>
    internal static FileOperations PngFiles { get; } = FileOperations.Exports with { WriteNewFile = FileOperations.WriteNewUserFile };

    internal static byte[] RenderPng( Session snapshot, Viewport viewport, float scale, Func<AssetId, ReadOnlyMemory<byte>?>? assets = null,
        bool antialiasing = true )
    {
        var width = checked(( int ) MathF.Ceiling( viewport.Size.Width * scale ));
        var height = checked(( int ) MathF.Ceiling( viewport.Size.Height * scale ));
        var scene = snapshot.Document.Active;
        var backdrop = snapshot.Document.BackdropOf( scene );
        var background = backdrop.Picture is null ? Backdrop.Live : backdrop;

        return DocumentRaster.Render( scene, background, viewport, width, height, assets ?? (_ => null),
            id => snapshot.Document.Assets.GetValueOrDefault( id ), antialiasing: antialiasing );
    }
}
