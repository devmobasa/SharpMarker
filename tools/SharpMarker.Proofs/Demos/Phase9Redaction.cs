using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Redacts with and without a desktop freeze, proves the freeze stays in memory and ends with undo or Go live, starts live over a
/// saved blur, applies all four modes over an image and saves a sanitized copy that leaves the original untouched.
/// </summary>
internal static partial class Phase9Redaction
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase9Redaction,
        "Exercise redaction, the in-memory desktop freeze and sanitized copies.", [ProofOptions.AppOption], [], [], Run );

    private static readonly string[] Modes = ["Secure", "BlackOut", "Blur", "Pixelate"];
}

file static class LocalNames
{
    internal const string Phase9Redaction = "phase9-redaction";
}
