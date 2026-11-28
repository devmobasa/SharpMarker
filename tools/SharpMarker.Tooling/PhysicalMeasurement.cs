using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

/// <summary>One bounded run on an explicitly supplied compositor, with acquired keyboard ownership and verified cursor restoration.</summary>
public static partial class PhysicalMeasurement
{
    private static readonly JsonSerializerOptions ReceiptJson = new( ) { WriteIndented = true };
}
