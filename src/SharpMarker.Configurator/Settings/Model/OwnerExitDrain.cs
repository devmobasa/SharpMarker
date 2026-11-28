namespace SharpMarker.Configurator.Model;

/// <summary>
/// The save a window is writing, which an owner that exits waits for so the process does not end mid-write, and whether the owner has begun
/// to exit, after which a close no longer asks about unsaved edits.
/// </summary>
internal sealed class OwnerExitDrain
{
    private TaskCompletionSource? _activeSave;

    /// <summary>Whether the owner has begun to exit.</summary>
    internal bool Exiting { get; private set; }

    /// <summary>The save being written, done once it finishes; with none, already done.</summary>
    internal Task ActiveSave => _activeSave?.Task ?? Task.CompletedTask;

    /// <summary>The owner begins to exit.</summary>
    internal void BeginExit( ) => Exiting = true;

    /// <summary>A save starts; the completion it returns goes to <see cref="SaveFinished"/> once the save is done.</summary>
    internal TaskCompletionSource SaveStarted( ) => _activeSave = new( TaskCreationOptions.RunContinuationsAsynchronously );

    /// <summary>The save that <see cref="SaveStarted"/> began is done, and an owner waiting for it may go on.</summary>
    internal void SaveFinished( TaskCompletionSource completion )
    {
        _activeSave = null;
        completion.TrySetResult( );
    }
}
