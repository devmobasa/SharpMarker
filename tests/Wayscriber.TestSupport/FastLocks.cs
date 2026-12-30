using Wayscriber.Config.Storage;

namespace Wayscriber.TestSupport;

/// <summary>Short lock retry budget for tests that hold a lock on purpose and assert refusal.</summary>
internal static class FastLocks
{
    internal const int RetryBudgetMilliseconds = 50;

    internal static TimeSpan RetryBudget { get; } = TimeSpan.FromMilliseconds( RetryBudgetMilliseconds );

    internal static FileOperations Operations { get; } = FileOperations.Durable with { LockRetryBudget = RetryBudget };
}
