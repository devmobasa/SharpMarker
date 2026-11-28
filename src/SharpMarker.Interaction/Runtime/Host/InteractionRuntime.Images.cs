using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal ImageCropSurface? ImageCrop { get; private set; }

    internal Outcome ImageCommand( string name )
    {
        var shape = State.PrimaryShape;
        if ( State.Selection.Length != 1 ||
             shape is null ||
             !State
                 .Kinds.For( shape )
                 .Capabilities.HasFlag( ShapeCapabilities.Image ) )
        {
            State.Notices.Tell( UiText.RuntimeNotices.SelectOneImageToCrop );

            return Outcome.Consumed;
        }

        if ( shape.Locked || shape.Group is { } group && State.Scene.Shapes.Any( target => target.Group == group && target.Locked ) )
        {
            State.Notices.Tell( UiText.RuntimeNotices.TheImageIsLocked );

            return Outcome.Consumed;
        }

        var image = ImageKind.Content( shape );
        if ( !State.Session.Document.Assets.TryGetValue( image.Asset, out var metadata ) )
        {
            Results.MissingImage( new( State.Scene.Id, image.Asset, shape.Id ), UiText.RuntimeNotices.ImageUnavailableRetryOrRemoveIt );

            return Outcome.Consumed;
        }

        FinishImageCrop( false );
        if ( name == CommandNames.ResetImageCrop )
        {
            return Publisher.Apply( SceneEdits.Replace( State.Scene, [ImageGeometry.Crop( image, null, metadata )] ), "Reset crop" );
        }

        State.Surfaces.Remove( new( SurfaceNames.Properties ) );
        ImageCrop = new( new ImageCropContext( this ), image, metadata );
        State.Surfaces.Push( ImageCrop );

        return Outcome.Consumed;
    }

    internal Outcome FinishImageCrop( bool keep )
    {
        var crop = ImageCrop;
        ImageCrop = null;
        if ( crop is null )
        {
            return Outcome.Ignored;
        }

        var snapshot = keep ? crop.Snapshot : null;
        State.PreviewSlot.Release( crop );
        State.Surfaces.Remove( crop.Id );

        return snapshot is not null ? Publisher.Apply( SceneEdits.Replace( State.Scene, [snapshot] ), "Crop" ) : Outcome.Consumed;
    }
}

internal sealed class ImageCropContext( InteractionRuntime owner ) : DocumentReadContext( owner.State ), IImageCropContext
{
    public UiText UiText => owner.UiText;

    public Outcome? HandleForwardedShortcut( KeyEvent key ) => owner.HandleForwardedShortcut( key );

    /// <summary>
    /// The crop's preview of its image. Nothing else holds the shared preview while a crop is open: the canvas refuses presses, and a command
    /// or a style edit ends the crop first.
    /// </summary>
    public void Preview( ImageCropSurface crop, ShapeId id, Func<Shape> shape )
    {
        var preview = new ScenePreview( owner.State.Scene, original => original.Id == id ? shape( ) : original, visual: ( ) => new ReplaceVisual( shape( ) ) );

        owner.State.PreviewSlot.Set( crop, preview );
    }

    public Outcome Finish( bool keep ) => owner.FinishImageCrop( keep );
}
