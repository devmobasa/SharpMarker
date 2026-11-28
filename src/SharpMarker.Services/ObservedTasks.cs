namespace SharpMarker.Services;

/// <summary>Observes a transport call that may finish after its caller's cancellation or timeout.</summary>
internal static class ObservedTasks
{
    internal static Task<T> Observe<T>( Task<T> task )
    {
        Observe( ( Task ) task );

        return task;
    }

    internal static Task Observe( Task task )
    {
        _ = task.ContinueWith( static completed => _ = completed.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );

        return task;
    }
}
