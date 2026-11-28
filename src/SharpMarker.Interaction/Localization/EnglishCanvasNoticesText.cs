namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCanvasNoticesText : CanvasNoticesText
{
    public EnglishCanvasNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _clearedOne = transform( "Cleared {0} drawing{1}" );
        _clearedMany = transform( "Cleared {0} drawings{1}" );
        _undoSuffix = transform( " · {0} to undo" );
        _stoppedImages = transform( "Stopped: the next step would bring back more images than a session can hold; delete unneeded pages first" );
        _undoImages = transform( "Undo would bring back more images than a session can hold; delete unneeded pages first" );
        _redoImages = transform( "Redo would bring back more images than a session can hold; delete unneeded pages first" );
        PickARegionOnTheLiveDesktop = transform( "Pick a region on the live desktop" );
        RegionNeedsDirectCapture = transform( "Capturing a region as an image needs direct capture of this output" );
        AllDrawingsAreLockedOrInALockedGroup = transform( "All drawings are locked or in a locked group" );
        SelectOneTextObject = transform( "Select one text object" );
        TheLastObjectActionCannotBeRepeated = transform( "The last object action cannot be repeated." );
        Rotate = transform( "Rotate" );
        ThisCommandIsNotAvailableInTheOverlay = transform( "This command is not available in the overlay" );
        TextKeptWaitAMomentBeforeClosing = transform( "Text kept · wait a moment before closing" );
        Exit = transform( "Exit" );
        Requested = transform( "Requested" );
    }

    public override string PickARegionOnTheLiveDesktop { get; }

    public override string RegionNeedsDirectCapture { get; }


    public override string AllDrawingsAreLockedOrInALockedGroup { get; }

    public override string SelectOneTextObject { get; }

    public override string TheLastObjectActionCannotBeRepeated { get; }

    public override string Rotate { get; }

    public override string ThisCommandIsNotAvailableInTheOverlay { get; }

    public override string TextKeptWaitAMomentBeforeClosing { get; }

    public override string Exit { get; }

    public override string Requested { get; }
}
