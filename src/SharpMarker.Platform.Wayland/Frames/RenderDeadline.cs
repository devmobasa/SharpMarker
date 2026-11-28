namespace SharpMarker.Platform.Wayland;

/// <summary>
/// When a paced render that waited for its frame callback paints: just before the output's next refresh rather than at the callback.
/// A compositor such as Hyprland composes right after each refresh and sends the frame callback then, so a render made at the callback
/// leaves out everything that arrives until the next one, a whole refresh of lag behind the pointer. Held until just before the next
/// refresh, the render carries the newest input that refresh can still show, and pacing stays at one frame per refresh.
/// </summary>
/// <remarks>
/// The refresh's period and phase come from presentation feedback, sampled now and then on the presentation clock. Without a recent
/// sample, with a variable refresh rate, or when painting takes too much of a refresh, nothing is held and the render goes at the
/// callback, as before. A held frame that commits and misses its refresh, seen from when its own callback comes, widens the margin
/// before the refresh, up to half a refresh; frames that make it, and renders too close to the refresh to hold, narrow it again. A
/// callback the owner thread reads late can pass for a miss; the margin then eases back within a few dozen frames. A tally of how many
/// renders were held, missed or went at the callback, and why, is reported every thirty seconds while frames go on and when the overlay
/// closes. Times are nanoseconds on the presentation clock; the owner thread is the only caller.
/// </remarks>
internal sealed class RenderDeadline
{
    /// <summary>What a render needs before the refresh besides its painting: the commit, the compositor taking it, and a wake's slack.</summary>
    internal const long SubmitNanoseconds = 700_000;

    /// <summary>A hold shorter than this gains less than waking for it costs.</summary>
    internal const long MinimumHoldNanoseconds = 200_000;

    /// <summary>How long after one sample of the refresh the next is asked for, while frames go on.</summary>
    internal const long SampleNanoseconds = 250_000_000;

    /// <summary>A sample older than this no longer says when the next refresh comes.</summary>
    internal const long StaleNanoseconds = 1_000_000_000;

    /// <summary>A presentation reported later than this after it happened is taken for another clock's and ignored.</summary>
    internal const long LatestReportNanoseconds = 100_000_000;

    /// <summary>How long a tally of paced renders runs before it is reported, while frames go on.</summary>
    internal const long TallyNanoseconds = 30_000_000_000;

    /// <summary>Recent painting fades by a sixteenth per frame, so one slow frame stops widening the lead within a few dozen.</summary>
    private const int PaintingFade = 16;

    /// <summary>
    /// A miss widens the margin by a quarter of a refresh, up to half of one; each frame that makes its refresh, and each render too close
    /// to it to hold, narrows it by a sixty-fourth.
    /// </summary>
    private const int MissStep = 4;

    private const int HitStep = 64;

    private const int MarginLimit = 2;

    /// <summary>The time between refreshes; zero while unknown.</summary>
    private long _refresh;

    /// <summary>A refresh the compositor reported.</summary>
    private long _presented;

    /// <summary>When <see cref="_presented"/> was learnt.</summary>
    private long _sampled;

    /// <summary>When a sample was last asked for, so one that never comes does not stop sampling.</summary>
    private long? _requested;

    /// <summary>How long recent frames took to paint, the slowest weighed most.</summary>
    private long _painting;

    /// <summary>What misses added before the refresh.</summary>
    private long _margin;

    /// <summary>When the held render paints.</summary>
    private long? _renderAt;

    /// <summary>The refresh the held render aims at, until a paint releases it.</summary>
    private long? _aim;

    /// <summary>The refresh a committed held frame aimed at, checked when its own callback comes.</summary>
    private long? _target;

    /// <summary>What paced renders did since <see cref="_tallied"/>.</summary>
    private Tally _tally;

    /// <summary>When the tally began; null while it is empty.</summary>
    private long? _tallied;

    /// <summary>How far ahead of the refresh a held render paints.</summary>
    internal long Lead => SubmitNanoseconds + 2 * _painting + _margin;

    /// <summary>The time between refreshes last learnt; zero while unknown.</summary>
    internal long Refresh => _refresh;

    /// <summary>Whether the next commit should ask for presentation feedback, to learn the refresh or keep it current.</summary>
    internal bool WantsSample( long now ) => _requested is not { } requested || now - requested >= SampleNanoseconds;

    /// <summary>Whether a render is held at <paramref name="now"/>; one due within <see cref="MinimumHoldNanoseconds"/> is due now.</summary>
    internal bool IsHeld( long now ) => _renderAt is { } at && at - now >= MinimumHoldNanoseconds;

    /// <summary>
    /// How long the held render still waits, in nanoseconds, which the owner loop polls for exactly: zero once it is due, until a paint
    /// releases it, so a loop that saw it held always wakes for it.
    /// </summary>
    internal long? Wait( long now ) => _renderAt is { } at ? Math.Max( 0, at - now ) : null;

    /// <summary>A paint goes ahead: the hold, if any, ends, and the refresh it aimed at is returned for <see cref="Committed"/>.</summary>
    internal long? Release( )
    {
        var aim = _aim;
        _renderAt = null;
        _aim = null;

        return aim;
    }

    /// <summary>
    /// A frame was committed: <paramref name="aim"/> is the refresh it was held for, from <see cref="Release"/>, or null when it was not
    /// held. Only a committed held frame's own callback says whether it made its refresh.
    /// </summary>
    internal void Committed( long? aim ) => _target = aim;

    /// <summary>
    /// The host moved to another output: what was learnt of the old one's refresh goes, with a hold and the margin, so nothing is held
    /// until the new one is sampled at its next commit. Painting and the tally stay.
    /// </summary>
    internal void Forget( )
    {
        _refresh = 0;
        _requested = null;
        _margin = 0;
        _renderAt = null;
        _aim = null;
        _target = null;
    }

    /// <summary>A commit asked for presentation feedback.</summary>
    internal void Requested( long now ) => _requested = now;

    /// <summary>
    /// The compositor presented a commit at <paramref name="presented"/>, refreshing every <paramref name="refresh"/>. A variable refresh
    /// rate, a missing period or a report from another clock forgets what was learnt, so nothing is held.
    /// </summary>
    internal void Presented( long presented, long refresh, bool vsync, long now )
    {
        if ( !vsync || refresh <= 0 || presented > now + refresh || now - presented > LatestReportNanoseconds )
        {
            _refresh = 0;

            return;
        }

        _presented = presented;
        _refresh = refresh;
        _sampled = now;
    }

    /// <summary>A frame took <paramref name="nanoseconds"/> to paint.</summary>
    internal void Painted( long nanoseconds ) => _painting = Math.Max( nanoseconds, _painting - _painting / PaintingFade );

    /// <summary>
    /// A frame callback came at <paramref name="now"/>. A held frame's callback says whether it made its refresh. When a render
    /// <paramref name="waited"/> for this callback and is <paramref name="allowed"/> to wait on, it is held until just before the next
    /// refresh; the tally counts it either way.
    /// </summary>
    internal void Called( long now, bool waited, bool allowed )
    {
        if ( _target is { } target )
        {
            Learn( now, now - target );
        }

        _target = null;
        _renderAt = null;
        _aim = null;
        if ( waited )
        {
            Hold( now, allowed );
        }
    }

    /// <summary>
    /// What paced renders did since the tally began, once it ran <see cref="TallyNanoseconds"/> or the overlay is
    /// <paramref name="closing"/>, and nothing when no render waited; taking it starts a new tally.
    /// </summary>
    internal Tally? TakeTally( long now, bool closing )
    {
        if ( _tallied is not { } since || !closing && now - since < TallyNanoseconds )
        {
            return null;
        }

        var tally = _tally;
        _tally = default;
        _tallied = null;

        return tally;
    }

    /// <summary>Holds a render that waited until just before the next refresh, or counts why it goes now.</summary>
    private void Hold( long now, bool allowed )
    {
        if ( !allowed )
        {
            Count( now, _tally with { Unpaced = _tally.Unpaced + 1 } );

            return;
        }

        if ( NextRefresh( now ) is not { } refresh )
        {
            Count( now, _tally with { Unknown = _tally.Unknown + 1 } );

            return;
        }

        var renderAt = refresh - Lead;
        if ( renderAt - now < MinimumHoldNanoseconds )
        {
            Ease( );
            Count( now, _tally with { Short = _tally.Short + 1 } );

            return;
        }

        _renderAt = renderAt;
        _aim = refresh;
        Count( now, _tally with { Held = _tally.Held + 1 } );
    }

    /// <summary>The tally after one more render or miss, begun at <paramref name="now"/> if it is the first.</summary>
    private void Count( long now, Tally tally )
    {
        _tallied ??= now;
        _tally = tally;
    }

    /// <summary>The first refresh after <paramref name="now"/>, or null without a current sample.</summary>
    private long? NextRefresh( long now )
    {
        if ( _refresh == 0 || now - _sampled > StaleNanoseconds )
        {
            return null;
        }

        var elapsed = now - _presented;
        var periods = elapsed < 0 ? 0 : elapsed / _refresh + 1;

        return _presented + periods * _refresh;
    }

    /// <summary>A held frame's callback came <paramref name="late"/> after the refresh it aimed at: past half a refresh, it missed.</summary>
    private void Learn( long now, long late )
    {
        if ( late > _refresh / 2 )
        {
            _margin = Math.Min( _margin + _refresh / MissStep, _refresh / MarginLimit );
            Count( now, _tally with { Missed = _tally.Missed + 1 } );

            return;
        }

        Ease( );
    }

    /// <summary>Narrows the margin by a sixty-fourth of a refresh.</summary>
    private void Ease( ) => _margin = Math.Max( 0, _margin - _refresh / HitStep );

    /// <summary>
    /// What paced renders that waited for their callback did over a while: <paramref name="Held"/> until just before the refresh, or
    /// painted at the callback because the refresh was <paramref name="Unknown"/>, too
    /// <paramref name="Short"/> a time was left before it, or they were <paramref name="Unpaced"/>: frame callbacks off for holding, no
    /// presentation clock to hold by, or a capture hiding the overlay. <paramref name="Missed"/> counts held frames whose callback came
    /// over half a refresh after their refresh, taken for misses, in the tally the callback falls in; one the owner thread read late counts
    /// too.
    /// </summary>
    internal readonly record struct Tally( int Held, int Missed, int Unknown, int Short, int Unpaced );
}
