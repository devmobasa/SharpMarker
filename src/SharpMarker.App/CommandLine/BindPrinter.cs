using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App;

/// <summary>The CLI entry point for the shared compositor binding text.</summary>
internal static class BindPrinter
{
    internal static string Launcher( ) => HyprlandBindText.Launcher( );

    internal static int Print( string syntax, bool cli, string launcher, string? commit, TextWriter output, ServiceText text ) =>
        HyprlandBindText.Print( syntax, cli, launcher, commit, output, text );
}
