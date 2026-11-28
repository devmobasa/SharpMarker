using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Session CLI and capture lifecycle against a private session in an owned compositor.</summary>
internal static partial class SessionCli
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.SessionCli,
        "Session inspection, safe clear, resume and capture startup overrides.", [ProofOptions.AppOption], [], [], Run );
}

file static class LocalNames
{
    internal const string SessionCli = "session-cli";
}
