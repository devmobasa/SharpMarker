using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The document, commands, motion and page switching both board browsers use.</summary>
internal interface IBoardBrowsing : IInteractionText, IInteractionClock
{
    bool BoardHints { get; }

    Document Document { get; }

    Scene Scene { get; }

    Size2 Size { get; }

    bool MotionReduced { get; }

    CommandCatalog Commands { get; }

    Outcome Run( string name, object? value = null );

    Outcome Show( SceneId page, Rect2? card = null );

    void KeyUsed( string command );
}

internal interface IBoardsPanelContext : IBoardBrowsing
{
    Rect2 FreeArea { get; }

    bool AltHeld { get; }

    string? Notice { get; }

    long? NoticeDeadline { get; }

    Availability Availability( string name, object? value = null );

    Outcome OpenMenu( Point2 anchor, string pane, string title, object? subject = null );

    void Close( );

    void ClosePicture( ImmutableArray<DisplayNode> picture, Point2 anchor );
}

internal interface IBoardPeekContext : IBoardBrowsing
{
    TimeSpan PeekDelay { get; }

    bool KeyHeld( KeyCode key );

    void ClosePeek( );

    Outcome OpenPanel( BoardPeekSurface.PeekItem? focus );
}
