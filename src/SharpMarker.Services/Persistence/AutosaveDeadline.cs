using SharpMarker.Config;
using SharpMarker.Foundation;

namespace SharpMarker.Services.Persistence;

/// <summary>Computes the next automatic save from elapsed monotonic durations and the current settings.</summary>
public static class AutosaveDeadline
{
    /// <summary>The longest wait between retries, unless the configured first wait is longer.</summary>
    private static readonly TimeSpan LongestRetryWait = TimeSpan.FromMinutes( 5 );

    /// <param name="failedAgo">How long ago the last save failed; none when it did not.</param>
    /// <param name="failures">How many saves in a row have failed; each one doubles the wait before the next try.</param>
    public static TimeSpan Next( SessionConfig settings, TimeSpan unsavedFor, TimeSpan idleFor, TimeSpan? failedAgo, int failures = 1 )
    {
        var idle = TimeSpan.FromMilliseconds( settings.AutosaveIdleMs ) - idleFor;
        var age = TimeSpan.FromSeconds( settings.AutosaveSeconds ) - unsavedFor;
        var due = idle < age ? idle : age;
        if ( failedAgo is { } failure )
        {
            var retry = RetryWait( settings, failures ) - failure;
            if ( retry > due )
            {
                due = retry;
            }
        }

        return due > TimeSpan.Zero ? due : TimeSpan.Zero;
    }

    private static TimeSpan RetryWait( SessionConfig settings, int failures )
    {
        var first = TimeSpan.FromMilliseconds( settings.AutosaveFailureBackoffMs );
        if ( first >= LongestRetryWait || first <= TimeSpan.Zero )
        {
            return first;
        }

        var backoff = new Backoff( first, LongestRetryWait );
        var wait = backoff.First;
        for ( var failure = 1; failure < failures && wait < backoff.Most; failure++ )
        {
            wait = backoff.After( wait );
        }

        return wait;
    }
}
