using SharpMarker.Domain;

namespace SharpMarker.App;

/// <summary>What happens to the background image's decode.</summary>
internal enum BackgroundStep
{
    /// <summary>Painting asked for <see cref="BackgroundChange.Asset"/>'s pixels and found none decoded.</summary>
    Painted,

    /// <summary>The image shown is no longer the one a retry waits for; another is still wanted when the asset is set.</summary>
    RetryDropped,

    /// <summary>A decode of the asset was admitted, or none is wanted when the asset is null.</summary>
    Requested,

    /// <summary>The decode of the requested asset found the codec busy; it retries at <see cref="BackgroundChange.RetryAt"/>.</summary>
    Deferred,

    /// <summary>A background decode failed, or its payload was refused.</summary>
    Failed,

    /// <summary>The asset's pixels were installed: decoded by a worker, or with a freeze.</summary>
    Installed,

    /// <summary>The requested asset's decode installed no pixels.</summary>
    Unreadable,

    /// <summary>The requested asset, not decoded, was installed in the session, so it is requested again.</summary>
    AssetArrived,

    /// <summary>The overlay hid.</summary>
    Hidden
}

/// <summary>A change to the background decode, with the asset and retry time the step needs; a value, so painting allocates nothing.</summary>
internal readonly record struct BackgroundChange( BackgroundStep Step, AssetId? Asset = null, long RetryAt = 0 );

/// <summary>
/// Where the decode of the background image, or of the frozen desktop behind a transparent page, stands. Only <see cref="After"/> makes a
/// state. A change a state does not name is a completion for an image no longer wanted, and leaves the state as it is: it arrives on the
/// owner thread, where a throw would end a hidden daemon. The decoded pixels themselves are held beside it until the renderer takes them.
/// </summary>
internal abstract record BackgroundDecode
{
    private BackgroundDecode( )
    {
    }

    /// <summary>The asset a decode was admitted or installed for; null while none is.</summary>
    internal virtual AssetId? Requested => null;

    /// <summary>Whether the renderer waits for the background's pixels instead of showing it missing.</summary>
    internal virtual bool Pending => false;

    /// <summary>The state <paramref name="change"/> leads to.</summary>
    internal abstract BackgroundDecode After( BackgroundChange change );

    /// <summary>The changes every state takes alike: a new request, an install and the end of a showing.</summary>
    private static BackgroundDecode? Common( BackgroundChange change ) => change.Step switch
    {
        BackgroundStep.Requested => change.Asset is { } asset ? new InFlight( asset ) : None.Now,
        BackgroundStep.Installed => new Ready( change.Asset!.Value ),
        _ => null
    };

    /// <summary>Nothing is wanted.</summary>
    internal sealed record None : BackgroundDecode
    {
        internal static None Now { get; } = new( );

        internal override BackgroundDecode After( BackgroundChange change ) => Common( change ) ?? change.Step switch
        {
            BackgroundStep.Painted => Wanted.Now,
            BackgroundStep.Failed or BackgroundStep.Hidden => this,
            _ => this
        };
    }

    /// <summary>Painting asked for pixels no decode was admitted for yet; the next step admits one.</summary>
    internal sealed record Wanted : BackgroundDecode
    {
        internal static Wanted Now { get; } = new( );

        internal override bool Pending => true;

        internal override BackgroundDecode After( BackgroundChange change ) => Common( change ) ?? change.Step switch
        {
            BackgroundStep.Painted => this,
            BackgroundStep.Failed or BackgroundStep.Hidden => None.Now,
            _ => this
        };
    }

    /// <summary>A decode of <paramref name="Asset"/> was admitted and has not installed anything yet.</summary>
    internal sealed record InFlight( AssetId Asset ) : BackgroundDecode
    {
        internal override AssetId? Requested => Asset;

        internal override bool Pending => true;

        internal override BackgroundDecode After( BackgroundChange change ) => Common( change ) ?? change.Step switch
        {
            BackgroundStep.Painted => change.Asset == Asset ? this : Wanted.Now,
            BackgroundStep.Deferred when change.Asset == Asset => new Deferred( Asset, change.RetryAt, true ),
            BackgroundStep.Failed => new Failed( Asset ),
            BackgroundStep.Unreadable when change.Asset == Asset => new Failed( Asset ),
            BackgroundStep.AssetArrived => Wanted.Now,
            BackgroundStep.Hidden => None.Now,
            _ => this
        };
    }

    /// <summary>
    /// The decode of <paramref name="Asset"/> found the codec busy and waits until <paramref name="RetryAt"/>. It stays pending for the renderer
    /// until a hide or a stale failure, and a later paint makes it pending again.
    /// </summary>
    internal sealed record Deferred( AssetId Asset, long RetryAt, bool Waiting ) : BackgroundDecode
    {
        internal override bool Pending => Waiting;

        internal override BackgroundDecode After( BackgroundChange change ) => Common( change ) ?? change.Step switch
        {
            BackgroundStep.Painted => Waiting ? this : this with { Waiting = true },
            BackgroundStep.RetryDropped => change.Asset is null ? None.Now : Wanted.Now,
            BackgroundStep.Failed or BackgroundStep.Hidden => Waiting ? this with { Waiting = false } : this,
            _ => this
        };
    }

    /// <summary>Pixels of <paramref name="Asset"/> were installed; the renderer has them, or has taken them.</summary>
    internal sealed record Ready( AssetId Asset ) : BackgroundDecode
    {
        internal override AssetId? Requested => Asset;

        internal override BackgroundDecode After( BackgroundChange change ) => Common( change ) ?? change.Step switch
        {
            BackgroundStep.Painted => Wanted.Now,
            BackgroundStep.Deferred when change.Asset == Asset => new Deferred( Asset, change.RetryAt, true ),
            BackgroundStep.Failed => this,
            BackgroundStep.Unreadable when change.Asset == Asset => new Failed( Asset ),
            BackgroundStep.Hidden => None.Now,
            _ => this
        };
    }

    /// <summary>The decode of <paramref name="Asset"/> failed or was unreadable; it shows as missing and is not tried again every frame.</summary>
    internal sealed record Failed( AssetId Asset ) : BackgroundDecode
    {
        internal override AssetId? Requested => Asset;

        internal override BackgroundDecode After( BackgroundChange change ) => Common( change ) ?? change.Step switch
        {
            BackgroundStep.Painted => change.Asset == Asset ? this : Wanted.Now,
            BackgroundStep.Deferred when change.Asset == Asset => new Deferred( Asset, change.RetryAt, true ),
            BackgroundStep.Failed => this,
            BackgroundStep.Unreadable when change.Asset == Asset => this,
            BackgroundStep.AssetArrived => None.Now,
            BackgroundStep.Hidden => None.Now,
            _ => this
        };
    }
}
