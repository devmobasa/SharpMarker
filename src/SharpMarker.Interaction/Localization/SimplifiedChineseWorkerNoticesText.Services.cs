using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseWorkerNoticesText
{
    private readonly string _aboutClipboardFailed;

    private readonly string _fallbackChooserFailed;

    private readonly string _settingsFailed;

    private readonly string _settingsIncomplete;

    private readonly string _aboutFailed;

    private readonly string _aboutIncomplete;

    private readonly string _folderOpenFailed;

    private readonly string _drawingsUnavailable;

    public override string AboutClipboardFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _aboutClipboardFailed, reason );

    public override string FallbackChooserFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _fallbackChooserFailed, reason );

    public override string SettingsFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _settingsFailed, reason );

    public override string SettingsIncomplete( string reason ) => string.Format( CultureInfo.InvariantCulture, _settingsIncomplete, reason );

    public override string AboutFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _aboutFailed, reason );

    public override string AboutIncomplete( string reason ) => string.Format( CultureInfo.InvariantCulture, _aboutIncomplete, reason );

    public override string FolderOpenFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _folderOpenFailed, reason );

    public override string DrawingsUnavailable( string reason ) => string.Format( CultureInfo.InvariantCulture, _drawingsUnavailable, reason );
}
