namespace SharpMarker.Configurator;

/// <summary>A newer release the owner's update check found: its version, and the HTTPS page About opens for it. Nothing is downloaded.</summary>
public sealed record AboutUpdate( string Version, Uri Page )
{
    /// <summary>The update an owner passed, or null when the version is blank or the page is not an absolute HTTPS address.</summary>
    internal static AboutUpdate? Parse( string version, string page )
    {
        if ( string.IsNullOrWhiteSpace( version ) || !Uri.TryCreate( page, UriKind.Absolute, out var uri ) || uri.Scheme != Uri.UriSchemeHttps )
        {
            return null;
        }

        return new( version.Trim( ), uri );
    }
}
