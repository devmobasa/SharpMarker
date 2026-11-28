namespace SharpMarker.TestSupport;

/// <summary>What the client attached to a surface since its last commit.</summary>
internal enum SurfaceAttachment
{
    Unchanged,
    Nothing,
    Buffer,
}

/// <summary>Where a layer surface is in its configure and map cycle.</summary>
internal enum SurfaceRole
{
    /// <summary>Created, or unmapped by a null attachment: the next commit without a buffer asks for a configure.</summary>
    Unconfigured,

    /// <summary>Configured and waiting for a buffer.</summary>
    Configured,

    /// <summary>A buffer is attached and committed.</summary>
    Mapped,
}

internal sealed class SurfaceState
{
    public bool WasUnmapped { get; set; }

    public uint Buffer { get; set; }

    public SurfaceAttachment Attached { get; set; }

    public SurfaceRole Role { get; set; }

    public List<uint> FrameCallbacks { get; } = [];

    /// <summary>Presentation feedback requested for the next commit.</summary>
    public List<uint> Feedback { get; } = [];
}
