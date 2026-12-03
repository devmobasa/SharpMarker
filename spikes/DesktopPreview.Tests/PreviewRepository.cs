namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The repository the preview tests run from, found by walking up to the solution file.</summary>
internal static class PreviewRepository
{
    internal static DirectoryInfo Root( )
    {
        var root = new DirectoryInfo( AppContext.BaseDirectory );
        while ( root is not null && !File.Exists( Path.Combine( root.FullName, "SharpMarker.slnx" ) ) )
        {
            root = root.Parent;
        }

        Assert.NotNull( root );

        return root;
    }
}
