namespace SharpMarker.Foundation;

/// <summary>What a caught exception is about, for the handlers that take every failure but one.</summary>
public static class FailureCause
{
    /// <summary>
    /// Whether memory has run out: the error says so itself, or it joins several failures and one of them does, at any depth. The inner
    /// exception of any other error is not looked at.
    /// </summary>
    public static bool IsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                           error is AggregateException aggregate && aggregate.InnerExceptions.Any( IsOutOfMemory );
}
