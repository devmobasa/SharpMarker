using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

public sealed record MeasurementRequest(
    string Binary,
    string Pointer,
    string SeedProbe,
    string Dotnet,
    string Output,
    string Monitor,
    JsonObject Provenance,
    IReadOnlyDictionary<string, string> CompositorEnvironment,
    bool PhysicalDisplay = true,
    int Shapes = 200,
    bool Fractional = false,
    bool FinishedToolbar = false,
    IReadOnlyList<string>? Gestures = null,
    JsonObject? Toolbar = null );
