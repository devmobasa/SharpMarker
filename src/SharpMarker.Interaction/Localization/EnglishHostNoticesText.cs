using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishHostNoticesText : HostNoticesText
{
    private readonly string _featureUnavailable;

    private readonly string _fixedSetting;

    private readonly string _updatesUnavailable;

    private readonly string _updateAvailable;

    public EnglishHostNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Features = TextTables.Translate( FeaturesTable, transform );
        _featureUnavailable = transform( "{0} is unavailable in {1}." );
        _fixedSetting = transform( "The daemon and the passthrough chip are not available in {0}." );
        _updatesUnavailable = transform( "Update checks are unavailable in {0}. Get new versions from {1}." );
        _updateAvailable = transform( "Update available: {0}" );
    }

    public override FrozenDictionary<HostFeature, string> Features { get; }

    public override string FeatureUnavailable( string feature, string app ) => string.Format( CultureInfo.InvariantCulture, _featureUnavailable, feature, app );

    public override string FixedSetting( string app ) => string.Format( CultureInfo.InvariantCulture, _fixedSetting, app );

    public override string UpdatesUnavailable( string app, string page ) => string.Format( CultureInfo.InvariantCulture, _updatesUnavailable, app, page );

    public override string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, _updateAvailable, version );

    private static Dictionary<HostFeature, string> FeaturesTable => new( )
    {
        [HostFeature.BackgroundSetup] = "Background mode setup",
        [HostFeature.CopyMarkdown] = "Copy as Markdown",
        [HostFeature.SaveBoardMarkdown] = "Save board as Markdown",
        [HostFeature.PasteAsNotes] = "Paste as notes",
        [HostFeature.Clipboard] = "Clipboard access",
        [HostFeature.SessionFiles] = "Session file access",
        [HostFeature.OperationCompletion] = "Operation completion"
    };
}
