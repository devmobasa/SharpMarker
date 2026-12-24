using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Boards;

/// <summary>What the boards and pages panel reads, and the commands it runs for the boards and pages in it.</summary>
internal sealed class BoardsPanelContext( InteractionRuntime owner ) : IBoardsPanelContext, IBoardPeekContext
{
    public UiText UiText => owner.UiText;

    public bool BoardHints => owner.BoardHoldHints;

    public Document Document => owner.State.Session.Document;

    /// <summary>The page shown.</summary>
    public Scene Scene => owner.State.Scene;

    /// <summary>The output's size, whose shape the pictures of pages keep.</summary>
    public Size2 Size => owner.State.Viewport.Size;

    public Rect2 FreeArea => owner.ChromeLayout.FreeArea;

    public InteractionClock Clock => owner.State.Clock;

    /// <summary>The strip appears where it rests instead of sliding in, as <c>ui.reducedMotion</c> asks.</summary>
    public bool MotionReduced => owner.State.Config.Ui.MotionReduced;

    /// <summary>Whether an Alt key is held down now.</summary>
    public bool AltHeld => owner.Held.Alt;

    public CommandCatalog Commands => owner.Commands;

    /// <summary>A notice still showing, such as why a change was just refused.</summary>
    public string? Notice => owner.State.Notices.Deadline is { } due && due > Clock.Timestamp ? owner.State.Notices.Text : null;

    public long? NoticeDeadline => owner.State.Notices.Deadline;

    public Availability Availability( string name, object? value = null ) => owner.Availability( name, value, UiText );

    /// <summary>Runs a command for a board or page of the panel, given as its value, or with none for the shown one.</summary>
    public Outcome Run( string name, object? value = null ) => owner.Execute( name, value, slow: true );

    /// <summary>Opens a menu of <paramref name="pane"/>'s rows at <paramref name="anchor"/>, over the panel, for a board or page if one is given.</summary>
    public Outcome OpenMenu( Point2 anchor, string pane, string title, object? subject = null ) =>
        owner.Chrome.OpenContextSurface( new ContextMenuSurface( owner.Panels, anchor, root: pane, title: title, subject: subject ) );

    public Outcome Show( SceneId page, Rect2? card = null ) => owner.Scenes.SwitchScene( page, card );

    /// <summary>A command's key used where the panel took it itself, which the tips count as the key being known.</summary>
    public void KeyUsed( string command ) => owner.Onboarding.Used( owner.Commands.Get( command ), slow: false );

    public void Close( ) => owner.State.Surfaces.Remove( BoardsPanelSurface.SurfaceId );

    /// <summary>Leaves the closing panel's picture to fade where it was, in place of a picture still fading, however the panel was opened.</summary>
    public void ClosePicture( ImmutableArray<DisplayNode> picture, Point2 anchor )
    {
        owner.State.Surfaces.Remove( ChromeSnapshotSurface.SurfaceId );
        owner.State.Surfaces.Push( new ChromeSnapshotSurface( owner.CanvasView, picture, anchor ) );
    }

    /// <summary>How long the peek's key is held before its strip shows, as <c>boards.peekDelayMs</c> asks.</summary>
    public TimeSpan PeekDelay => TimeSpan.FromMilliseconds( owner.State.Config.Boards.PeekDelayMs );

    /// <summary>Whether a key is down now, wherever its press went; the board peek ends once the key holding it is not.</summary>
    public bool KeyHeld( KeyCode key ) => owner.Held.KeyHeld( key );

    public void ClosePeek( ) => owner.State.Surfaces.Remove( BoardPeekSurface.SurfaceId );

    /// <summary>Opens the boards and pages panel in place of the peek, on a card's page or board, else on the page shown.</summary>
    public Outcome OpenPanel( BoardPeekSurface.PeekItem? focus ) => owner.Scenes.OpenBoardsPanel( focus );
}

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
