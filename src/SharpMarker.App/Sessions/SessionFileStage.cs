using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.App;

/// <summary>
/// Where the session panel's file operation (open, save as, move, new, home, clear) stands: none; waiting for the save in flight, with
/// its request, so the session it works on is saved first; its worker running; or what the worker made being handed to the controller,
/// which adopts the session it opened. One runs at a time, as its operation slot admits one. <see cref="After"/> is the only transition,
/// and says besides what the coordinator does: start the worker, or end a waiting request as cancelled or as given up after its save
/// failed. A pair that does not apply leaves the stage as it was, since a late completion is ignored and a throw would end the daemon.
/// </summary>
internal abstract record SessionFileStage
{
    internal static readonly SessionFileStage Idle = new None( );

    internal SessionFileStep After( SessionFileEvent change ) => (this, change) switch
    {
        (_, SessionFileEvent.Waited waited ) => new( new Waiting( waited.Request ) ),
        (_, SessionFileEvent.WorkerStarted started ) => new( new Running( started.Operation ) ),
        (Running running, SessionFileEvent.WorkerEnded ended ) when running.Operation == ended.Operation => new( Idle ),
        (Waiting waiting, SessionFileEvent.Cancelled cancelled ) when waiting.Request.Operation == cancelled.Operation =>
            new( Idle, SessionFileStageWork.Cancel, waiting.Request ),
        (Waiting waiting, SessionFileEvent.SaveEnded { Saving: false } ended ) => waiting.Saved( ended.MayGoOn ),
        (None, SessionFileEvent.Delivered delivered ) => new( new Delivering( delivered.Operation, delivered.Delivery ) ),
        (Delivering, SessionFileEvent.DeliveryEnded ) => new( Idle ),
        _ => new( this )
    };

    private sealed record None : SessionFileStage;

    /// <summary>The operation waits for the existing save to end; recovery copies do not require that save to succeed.</summary>
    internal sealed record Waiting( SessionFileRequest Request ) : SessionFileStage
    {
        /// <summary>The save it waited for ended: the worker starts, or the request ends unstarted.</summary>
        internal SessionFileStep Saved( bool mayGoOn ) => new( Idle, mayGoOn ? SessionFileStageWork.Start : SessionFileStageWork.GiveUp, Request );
    }

    /// <summary>The operation's worker runs; it is the one workers cancelled by a hide keep.</summary>
    internal sealed record Running( OperationId Operation ) : SessionFileStage;

    /// <summary>The worker's delivery is handed to the controller; the session it opened is adopted when the controller accepts it.</summary>
    internal sealed record Delivering( OperationId Operation, SessionFileDelivery Delivery ) : SessionFileStage;
}

/// <summary>What the coordinator does after a change of the stage, besides keeping it.</summary>
internal enum SessionFileStageWork
{
    None,

    /// <summary>The worker of <see cref="SessionFileStep.Request"/> starts.</summary>
    Start,

    /// <summary>The waiting request ends as cancelled.</summary>
    Cancel,

    /// <summary>The waiting request ends unstarted: the save it waited for failed, or the daemon is stopping.</summary>
    GiveUp
}

/// <summary>The stage after a change, what the coordinator does besides, and the request it does it for.</summary>
internal readonly record struct SessionFileStep( SessionFileStage Next, SessionFileStageWork Work = SessionFileStageWork.None,
    SessionFileRequest? Request = null );

/// <summary>What happens to the session panel's file operation.</summary>
internal abstract record SessionFileEvent
{
    internal static readonly SessionFileEvent HandedOver = new DeliveryEnded( );

    /// <summary><see cref="Request"/> came while a save is in flight, and waits for it.</summary>
    internal sealed record Waited( SessionFileRequest Request ) : SessionFileEvent;

    /// <summary>The worker of <see cref="Operation"/> started.</summary>
    internal sealed record WorkerStarted( OperationId Operation ) : SessionFileEvent;

    /// <summary>The worker of <see cref="Operation"/> reported, or could not start.</summary>
    internal sealed record WorkerEnded( OperationId Operation ) : SessionFileEvent;

    /// <summary>The user or the controller cancelled <see cref="Operation"/>.</summary>
    internal sealed record Cancelled( OperationId Operation ) : SessionFileEvent;

    /// <summary>A save ended; Saving when another runs, and MayGoOn when the pending action may start and the daemon continues.</summary>
    internal sealed record SaveEnded( bool Saving, bool MayGoOn ) : SessionFileEvent;

    /// <summary>The worker of <see cref="Operation"/> made <see cref="Delivery"/>, which is handed to the controller.</summary>
    internal sealed record Delivered( OperationId Operation, SessionFileDelivery Delivery ) : SessionFileEvent;

    /// <summary>The controller has taken the delivery.</summary>
    internal sealed record DeliveryEnded : SessionFileEvent;
}
