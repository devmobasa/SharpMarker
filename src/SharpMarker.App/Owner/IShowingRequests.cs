namespace SharpMarker.App;

/// <summary>
/// What the desktop's inputs (the tray, global shortcuts and the activation socket) ask of the overlay's showing lifecycle, which decides
/// against what is pending.
/// </summary>
internal interface IShowingRequests
{
    void Toggle( ToggleRequested request );

    bool AnswerQuestion( );

    /// <summary>Turns passthrough on or off in the overlay shown, or shows a hidden overlay with it on.</summary>
    void Passthrough( );

    void Draw( DrawRequested request );

    void DrawToggle( bool pressed, long session, long timestamp );

    void LoseDrawingShortcuts( long session );

    /// <summary>The hold ends: its source can no longer deliver a release.</summary>
    void EndHold( );

    /// <summary>Runs a daemon command in the overlay shown, or queues it for the showing it starts.</summary>
    void RequestCommand( string name, bool fromActivationSocket = false );

    /// <summary>Runs or queues a request from <c>--do</c> or <c>--ask</c> and answers it.</summary>
    void RequestRemoteCommand( RemoteAsked received );

    /// <summary>A daemon control request: show, show or hide, passthrough on or off, or its drawing.</summary>
    void Control( OwnerResult request );

    /// <summary>Stops the owner loop, as <c>wayscriber --stop</c> asks.</summary>
    void Stop( );

    /// <summary>Whether a new daemon may take the profile: the compositor this one was started in has ended, and no overlay is wanted.</summary>
    bool CanYield( );

    /// <summary>The tray switched the board: that deliberate choice owns the session, and a hidden overlay shows on the board.</summary>
    void AdoptTrayBoard( );
}
