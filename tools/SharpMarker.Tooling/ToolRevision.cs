using System.Reflection;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>
/// The Git revision this tool was built from. The SDK appends it to the informational version (SourceLink), so receipts can
/// name the harness revision and owner commands can refuse a tool that does not match the checkout it measures.
/// </summary>
public static class ToolRevision
{
    public static string Version { get; } = typeof( ToolRevision ).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>( )
                                                ?.InformationalVersion ??
                                            "unknown";

    public static string? Current { get; } = Parse( Version );

    public static string? Parse( string version )
    {
        var match = Regex.Match( version, LocalNames.Value09aF40 );

        return match.Success ? match.Groups[1].Value : null;
    }
}

file static class LocalNames
{
    internal const string Value09aF40 = "\\+([0-9a-f]{40})$";
}
