using SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>Computes the next automatic save from elapsed monotonic durations and the current settings.</summary>
public static class AutosaveDeadline
{
    public static TimeSpan Next( SessionConfig settings, TimeSpan unsavedFor, TimeSpan idleFor, TimeSpan? failedAgo )
    {
        var idle = TimeSpan.FromMilliseconds( settings.AutosaveIdleMs ) - idleFor;
        var age = TimeSpan.FromSeconds( settings.AutosaveSeconds ) - unsavedFor;
        var due = idle < age ? idle : age;
        if ( failedAgo is { } failure )
        {
            var retry = TimeSpan.FromMilliseconds( settings.AutosaveFailureBackoffMs ) - failure;
            if ( retry > due )
            {
                due = retry;
            }
        }

        return due > TimeSpan.Zero ? due : TimeSpan.Zero;
    }
}
