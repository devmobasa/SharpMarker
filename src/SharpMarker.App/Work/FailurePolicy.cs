namespace SharpMarker.App;

internal static class FailurePolicy
{
    internal static bool IsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                             error is AggregateException aggregate && aggregate.InnerExceptions.Any( IsOutOfMemory );
}
