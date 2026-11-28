namespace SharpMarker.TestSupport;

/// <summary>Hang guards for test handshakes; assertions must not depend on elapsed time.</summary>
internal static class TestTimeouts
{
    public const int HandshakeGuardSeconds = 10;
}
