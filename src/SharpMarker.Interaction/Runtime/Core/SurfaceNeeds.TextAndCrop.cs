using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The text editor's document reads, publication, preview and clipboard operations.</summary>
internal interface ITextContext : ISceneRead, ISessionRead, IShapeGeometry, IInteractionText, IInteractionClock
{
    Outcome FinishText( bool keep, bool exit );

    Outcome BeginText( Point2 point );

    Outcome Apply( EditResult<Scene> result, string label, out bool published, PublicationIntent intent );

    bool ValidProperty( string id, PropertyValue value, IEnumerable<Shape> shapes );

    float VisibleCanvasBottom { get; }

    Outcome WriteText( string text, TextCopied completion );

    (Outcome Outcome, OperationId? Operation) ReadText( Guid generation, int revision );

    void GuardExit( );

    void TellCheckboxLimit( );

    void SetPreview( object owner, ScenePreview preview );

    void ReleasePreview( object owner );
}

/// <summary>The crop's geometry, its preview and finishing or forwarding its keys.</summary>
internal interface IImageCropContext : IViewportRead, IShapeGeometry, IInteractionText
{
    Outcome? HandleForwardedShortcut( KeyEvent key );

    void Preview( ImageCropSurface crop, ShapeId id, Func<Shape> shape );

    Outcome Finish( bool keep );
}
