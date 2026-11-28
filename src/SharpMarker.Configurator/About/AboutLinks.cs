using System.Text;

namespace SharpMarker.Configurator;

/// <summary>
/// The pages About opens, all on wayscriber.com as in Wayscriber 0.9's About: the site carries the documentation and the release notes
/// and decides where a report goes, so a build already installed never needs a new address.
/// </summary>
internal static class AboutLinks
{
    /// <summary>The site's name, which the Website row shows.</summary>
    internal const string Host = "wayscriber.com";

    internal const string Website = "https://wayscriber.com/";

    internal const string Documentation = "https://wayscriber.com/docs/";

    internal const string ReleaseNotes = "https://wayscriber.com/docs/release-notes.html";

    internal const string Report = "https://wayscriber.com/report";

    /// <summary>
    /// Starts the fragment that carries the build details to the report page, which fills them into the report form. A browser never
    /// sends the fragment to the server, so the details stay out of its logs.
    /// </summary>
    private const string DetailsFragment = "#d=";

    /// <summary>The report page with <paramref name="details"/> in its fragment, as standard Base64 of their UTF-8 text.</summary>
    internal static Uri ReportWith( string details ) => new( Report + DetailsFragment + Convert.ToBase64String( Encoding.UTF8.GetBytes( details ) ) );
}
