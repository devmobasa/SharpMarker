namespace SharpMarker.App;

/// <summary>
/// The steps of <see cref="ActiveApplication.RunLoop"/>'s shutdown and <see cref="ActiveApplication.Dispose"/>, in the order they run.
/// Waits before the final save share a 10 s budget: style watcher, recovery notices, configuration watcher and its reader, operations,
/// background jobs, questions, recording and frozen PNGs. The final save comes after the first drain, so that it holds everything the
/// workers delivered. After it, within 30 s from the start of shutdown, run settings writes, the second drain, any remaining background
/// jobs, the folder request and the activation reply.
/// </summary>
internal enum ShutdownStep
{
    StopShowing,
    StopActivation,
    UnmapOverlay,
    EndDesktop,
    ReleaseActivationSignal,
    CancelBackgroundWork,
    StopStyleWatcher,
    WaitForRecoveries,
    StopConfigurationWatcher,
    WaitForConfigurationWatcher,
    FinishWorkers,
    BackgroundJobs,
    FinishQuestions,
    EndRecording,
    FinishFrozenPngs,
    DrainBeforeSave,
    PrepareControllerShutdown,
    SaveSession,
    WaitForSettings,
    DrainAfterSave,
    FinishRemainingJobs,
    WaitForOpenFolder,
    WaitForActivationReply,
    DisposeOutputLookups,
    DisposeBackgroundJobs,
    DisposeStopDesktop
}
