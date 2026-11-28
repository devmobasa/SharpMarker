using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// Presentation time: the clock's while running; while a menu, the palette or another surface holds the pointer, the moment the pause
/// began, so laser ink, its trail and click rings stand still. Every presentation timestamp is read through <see cref="At"/>, and
/// <see cref="Change"/> is the only writer: a pause keeps the moment it began, and its end says how long it lasted, by which the stored
/// times are shifted.
/// </summary>
internal sealed class PresentationClock( InteractionClock clock )
{
    private long? _pausedAt;

    internal bool Paused => _pausedAt is not null;

    /// <summary>The presentation time at <paramref name="now"/>.</summary>
    internal long At( long now ) => _pausedAt ?? now;

    /// <summary>The presentation time now.</summary>
    internal long Now => At( clock.Timestamp );

    /// <summary>
    /// Pauses at <paramref name="now"/>, keeping a pause already begun, or resumes. Returns how long a pause that ended lasted, never less than
    /// nothing; null when none ended.
    /// </summary>
    internal long? Change( bool paused, long now )
    {
        if ( paused )
        {
            _pausedAt ??= now;

            return null;
        }

        if ( _pausedAt is not { } start )
        {
            return null;
        }

        _pausedAt = null;

        return Math.Max( 0, now - start );
    }
}
